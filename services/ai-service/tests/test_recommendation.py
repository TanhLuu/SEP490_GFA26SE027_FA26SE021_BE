from advisory_helpers import entitled_projection
import asyncio
import logging
from dataclasses import replace
from hashlib import sha256
from uuid import uuid4
import pytest
from sqlalchemy import func, select, text
from sqlalchemy.exc import IntegrityError
from usage_policy_helpers import PolicySettings as Settings, policy
from app.services.usage_policy import apply_configuration
from app.db.session import Database
from app.models import AiRecommendationResult, AiRecommendationRun
from app.providers.openai_compatible import OpenAiCompatibleTransport
from app.schemas.matching import CandidateProjectionRequest, MatchRequest
from app.services.candidate_projection import CandidateProjectionService
from app.services.errors import ErrorCode, ExecutionError
from app.services.recommendation_service import RecommendationService
from conftest import migrate, test_database_url as database_url

async def test_recommendation_ranking_idempotency_and_concurrency_workflow(monkeypatch, caplog):
    caplog.set_level(logging.DEBUG)
    url = database_url('recommendations')
    migrate(url, 'downgrade', 'base')
    migrate(url)
    database = Database(url)
    settings = Settings(AI_ENVIRONMENT='Test', AI_MATCH_DEFAULT_TOP_K=2, AI_MATCH_MAX_TOP_K=3)
    settings=apply_configuration(settings,policy(matching_requests_per_company_minute=100),1)
    projection, service = (CandidateProjectionService(database, settings), RecommendationService(database, settings))
    tenant, other_tenant = (uuid4(), uuid4())
    query_marker, profile_marker = ('querymarker' + uuid4().hex, 'profilemarker' + uuid4().hex)
    provider_calls = 0

    async def forbidden_provider(*args, **kwargs):
        nonlocal provider_calls
        provider_calls += 1
        raise AssertionError('Matching must not invoke a provider')
    monkeypatch.setattr(OpenAiCompatibleTransport, 'complete', forbidden_provider)
    request = MatchRequest(tenant_id=tenant, subject_type='NEED', external_subject_id='subject-1', subject_version='v1', query_text='  solar\r\n' + query_marker + '  ', idempotency_key='first', top_k=2, owner_company_id=uuid4())
    try:
        candidates = []
        for external, count in (('a', 3), ('b', 2), ('c', 1)):
            candidates.append(await projection.ingest(CandidateProjectionRequest(tenant_id=tenant, external_candidate_id=external, source_version='v1', display_name='Company ' + external, profile_text=('solar ' + query_marker + ' ') * count + profile_marker)))
        other = await projection.ingest(CandidateProjectionRequest(tenant_id=other_tenant, external_candidate_id='other', source_version='v1', profile_text='solar ' + query_marker))
        async with database.sessions.begin() as session:
            session.add_all(entitled_projection(t,capability="B2B_NETWORKING") for t in [tenant, other_tenant])
        result = await service.recommend(request)
        assert result.status == 'SUCCEEDED' and result.candidate_count == 2 and (not result.duplicate)
        assert [item.candidate_id for item in result.recommendations] == [item.candidate_id for item in candidates[:2]]
        assert [item.rank for item in result.recommendations] == [1, 2]
        assert all((item.score > 0 and item.score_kind == 'LEXICAL_FTS' and (item.reason_code == 'LEXICAL_MATCH') for item in result.recommendations))
        assert all((not hasattr(item, 'profile_text') and item.candidate_id != other.candidate_id for item in result.recommendations))
        async with database.sessions() as session:
            saved = await session.get(AiRecommendationRun, result.recommendation_run_id)
            assert saved.status == 'SUCCEEDED' and saved.completed_at >= saved.started_at and (saved.candidate_count == 2)
            assert saved.query_sha256 == sha256(('solar\n' + query_marker).encode()).hexdigest()
            assert len(saved.request_fingerprint) == len(saved.candidate_set_fingerprint) == 64
            assert await session.scalar(select(func.count()).select_from(AiRecommendationResult).where(AiRecommendationResult.recommendation_run_id == saved.id)) == 2
        duplicate = await service.recommend(request)
        assert duplicate.duplicate and duplicate.recommendation_run_id == result.recommendation_run_id and (duplicate.recommendations == result.recommendations)
        for changes in ({'query_text': 'solar'}, {'subject_version': 'v2'}, {'top_k': 1}):
            with pytest.raises(ExecutionError) as conflict:
                await service.recommend(request.model_copy(update=changes))
            assert conflict.value.code == ErrorCode.RECOMMENDATION_IDEMPOTENCY_CONFLICT
        other_result = await service.recommend(request.model_copy(update={'tenant_id': other_tenant}))
        assert other_result.candidate_count == 1 and other_result.recommendations[0].candidate_id == other.candidate_id
        await projection.ingest(CandidateProjectionRequest(tenant_id=tenant, external_candidate_id='a', source_version='v2', profile_text=('solar ' + query_marker + ' ') * 3 + 'new approved version'))
        with pytest.raises(ExecutionError) as changed_set:
            await service.recommend(request)
        assert changed_set.value.code == ErrorCode.RECOMMENDATION_IDEMPOTENCY_CONFLICT
        concurrent_service = RecommendationService(database, settings)
        matching_type = type(concurrent_service.matching)
        original_rank = matching_type.rank
        barrier = asyncio.Barrier(6)

        async def synchronized_rank(matching, session, prepared):
            ranked = await original_rank(matching, session, prepared)
            await barrier.wait()
            return ranked
        concurrent_request = request.model_copy(update={'idempotency_key': 'concurrent'})
        # recommend refreshes MatchingService from the runtime policy on every call.
        # Patch the class in this block so the barrier covers the actual six transactions.
        with monkeypatch.context() as patch:
            patch.setattr(matching_type, 'rank', synchronized_rank)
            concurrent = await asyncio.gather(*(concurrent_service.recommend(concurrent_request) for _ in range(6)))
        assert len({item.recommendation_run_id for item in concurrent}) == 1
        assert sum((not item.duplicate for item in concurrent)) == 1 and sum((item.duplicate for item in concurrent)) == 5
        assert all((item.recommendations == concurrent[0].recommendations for item in concurrent))
        async with database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiRecommendationRun).where(AiRecommendationRun.tenant_id == tenant, AiRecommendationRun.idempotency_key == 'concurrent')) == 1
            rows = (await session.scalars(select(AiRecommendationResult).where(AiRecommendationResult.recommendation_run_id == concurrent[0].recommendation_run_id))).all()
            assert len(rows) == len({item.rank for item in rows}) == len({item.candidate_id for item in rows}) == 2
        empty = await service.recommend(request.model_copy(update={'query_text': 'noeligiblematch' + uuid4().hex, 'idempotency_key': 'empty'}))
        assert empty.status == 'SUCCEEDED' and empty.candidate_count == 0 and (empty.recommendations == ())
        assert (await service.recommend(request.model_copy(update={'query_text': 'solar', 'idempotency_key': None, 'top_k': 1}))).candidate_count == 1
        for index, changes in enumerate(({'query_text': ' '}, {'query_text': 'x' * (settings.match_max_query_chars + 1)}, {'top_k': 4}, {'subject_type': 'EVENT'}, {'subject_type': 'OPPORTUNITY'})):
            with pytest.raises(ExecutionError) as invalid:
                await service.recommend(request.model_copy(update={**changes, 'idempotency_key': f'invalid-{index}'}))
            assert invalid.value.code == ErrorCode.MATCH_INVALID_INPUT
        broken = RecommendationService(database, settings)
        rank = type(broken.matching).rank

        async def duplicate_candidate(matching, session, prepared):
            rows = await rank(matching, session, prepared)
            return (rows[0], replace(rows[0], rank=rows[0].rank))
        with monkeypatch.context() as patch:
            patch.setattr(type(broken.matching), 'rank', duplicate_candidate)
            with pytest.raises(ExecutionError) as rolled_back:
                await broken.recommend(request.model_copy(update={'idempotency_key': 'rollback'}))
        assert str(rolled_back.value) == ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE.value
        async with database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiRecommendationRun).where(AiRecommendationRun.tenant_id == tenant, AiRecommendationRun.idempotency_key == 'rollback')) == 0
            for table in ('ai_recommendation_runs', 'ai_recommendation_results'):
                values = (await session.execute(text(f'SELECT row_to_json(t)::text FROM {table} t'))).scalars().all()
                assert all((marker not in value for value in values for marker in (query_marker, profile_marker)))
        with pytest.raises(IntegrityError):
            async with database.sessions.begin() as session:
                await session.execute(text('DELETE FROM ai_match_candidates WHERE id=:id'), {'id': candidates[0].candidate_id})
        assert provider_calls == 0 and all((marker not in caplog.text for marker in (query_marker, profile_marker)))
    finally:
        await database.close()
