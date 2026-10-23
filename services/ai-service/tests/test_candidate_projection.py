import asyncio
import json
import logging
from datetime import timedelta
from hashlib import sha256
from uuid import uuid4
import pytest
from pydantic import ValidationError
from sqlalchemy import func, select, text
from sqlalchemy.exc import IntegrityError
from usage_policy_helpers import PolicySettings as Settings
from app.db.base import utc_now
from app.db.session import Database
from app.models import AiMatchCandidate
from app.schemas.matching import CandidateProjectionRequest, MatchRequest
from app.services.candidate_projection import CandidateProjectionService
from app.services.errors import ErrorCode, ExecutionError
from app.services.matching_service import MatchingService
from conftest import migrate, test_database_url as database_url

async def test_candidate_projection_versioning_and_tenant_matching_workflow(caplog):
    caplog.set_level(logging.DEBUG)
    url = database_url('candidates')
    migrate(url, 'downgrade', 'base')
    migrate(url)
    database = Database(url)
    settings = Settings(AI_ENVIRONMENT='Test', AI_MATCH_MAX_PROFILE_CHARS=1000, AI_MATCH_MAX_QUERY_CHARS=100, AI_MATCH_DEFAULT_TOP_K=2, AI_MATCH_MAX_TOP_K=3)
    projection, matching = (CandidateProjectionService(database, settings), MatchingService(database, settings))
    tenant, other_tenant = (uuid4(), uuid4())
    marker = 'synthetic-profile-' + uuid4().hex
    request = CandidateProjectionRequest(tenant_id=tenant, external_candidate_id='a', source_version='v1', display_name='Approved company projection', profile_text='  solar\r\nsolar solar collaboration ' + marker + '  ')
    query = MatchRequest(tenant_id=tenant, subject_type='NEED', external_subject_id='need-1', subject_version='1', query_text='solar', top_k=3, owner_company_id=uuid4())
    try:
        first = await projection.ingest(request)
        normalized = request.profile_text.replace('\r\n', '\n').strip()
        assert first.profile_sha256 == sha256(normalized.encode()).hexdigest()
        replay = await projection.ingest(request.model_copy(update={'profile_text': normalized}))
        assert replay.duplicate and replay.candidate_id == first.candidate_id
        assert all((item.duplicate for item in await asyncio.gather(*(projection.ingest(request) for _ in range(4)))))
        async with database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiMatchCandidate)) == 1
            saved = await session.get(AiMatchCandidate, first.candidate_id)
            assert saved.profile_text == normalized and saved.search_vector and (saved.created_at.utcoffset() == timedelta(0))
        with pytest.raises(ExecutionError) as conflict:
            await projection.ingest(request.model_copy(update={'profile_text': 'solar changed immutable version'}))
        assert conflict.value.code == ErrorCode.MATCH_CANDIDATE_VERSION_CONFLICT
        latest = await projection.ingest(request.model_copy(update={'source_version': 'v2'}))
        await projection.ingest(request)
        async with database.sessions() as session:
            assert not (await session.get(AiMatchCandidate, first.candidate_id)).is_active
            assert (await session.get(AiMatchCandidate, latest.candidate_id)).is_active
        b = await projection.ingest(request.model_copy(update={'external_candidate_id': 'b', 'profile_text': 'solar solar collaboration'}))
        c = await projection.ingest(request.model_copy(update={'external_candidate_id': 'c', 'profile_text': 'solar solar collaboration'}))
        other = await projection.ingest(request.model_copy(update={'tenant_id': other_tenant, 'external_candidate_id': 'a'}))
        inactive = await projection.ingest(request.model_copy(update={'external_candidate_id': 'inactive'}))
        assert not await projection.deactivate_candidate(other_tenant, 'inactive')
        assert await projection.deactivate_candidate(tenant, 'inactive')
        expired = await projection.ingest(request.model_copy(update={'external_candidate_id': 'expired', 'expires_at': utc_now() - timedelta(seconds=1)}))
        hits = await matching.match(query)
        assert [hit.candidate_id for hit in hits] == [latest.candidate_id, b.candidate_id, c.candidate_id]
        assert hits == await matching.match(query)
        assert all((hit.score > 0 and hit.candidate_id not in (first.candidate_id, other.candidate_id, inactive.candidate_id, expired.candidate_id) for hit in hits))
        assert len(await matching.match(query.model_copy(update={'top_k': None}))) == 2
        assert len(await matching.match(query.model_copy(update={'top_k': 1}))) == 1
        assert (await matching.match(query.model_copy(update={'tenant_id': other_tenant})))[0].candidate_id == other.candidate_id
        assert await matching.match(query.model_copy(update={'query_text': "' ; DROP TABLE ai_match_candidates; --"})) == ()
        for changes in ({'query_text': ' '}, {'query_text': 'q' * 101}, {'query_text': 'bad\x00query'}, {'top_k': 4}):
            with pytest.raises(ExecutionError) as invalid:
                await matching.match(query.model_copy(update=changes))
            assert invalid.value.code == ErrorCode.MATCH_INVALID_INPUT
        for value, code in ((' ', ErrorCode.MATCH_INVALID_INPUT), ('x' * 1001, ErrorCode.MATCH_CANDIDATE_TOO_LARGE), ('bad\x00profile', ErrorCode.MATCH_INVALID_INPUT), ('Authorization: Bearer synthetic-only', ErrorCode.MATCH_INVALID_INPUT)):
            with pytest.raises(ExecutionError) as invalid:
                await projection.ingest(request.model_copy(update={'profile_text': value}))
            assert invalid.value.code == code
        for options in ({'AI_MATCH_DEFAULT_TOP_K': 21}, {'AI_MATCH_MAX_PROFILE_CHARS': 0}, {'AI_MATCH_MAX_QUERY_CHARS': 0}, {'AI_MATCH_MAX_TOP_K': 101}):
            with pytest.raises(ValidationError):
                Settings(**options)
        for changes in ({'candidate_type': 'EVENT'}, {'source_service_url': 'unsupported'}, {'expires_at': utc_now().replace(tzinfo=None)}):
            with pytest.raises(ValidationError):
                CandidateProjectionRequest(**{**request.model_dump(), **changes})
        with pytest.raises(IntegrityError):
            async with database.sessions.begin() as session:
                session.add(AiMatchCandidate(tenant_id=tenant, candidate_type='EVENT', external_candidate_id='bad', source_version='1', profile_text='valid profile', profile_sha256='a' * 64))
                await session.flush()
        with pytest.raises(IntegrityError):
            async with database.sessions.begin() as session:
                session.add(AiMatchCandidate(tenant_id=tenant, candidate_type='COMPANY', external_candidate_id='a', source_version='another-active', profile_text='valid profile', profile_sha256='a' * 64))
                await session.flush()
        async with database.sessions() as session:
            await session.execute(text('SET LOCAL enable_seqscan=off'))
            plan = await session.scalar(text("EXPLAIN (FORMAT JSON) SELECT id FROM ai_match_candidates WHERE search_vector @@ plainto_tsquery('simple', :query)"), {'query': 'solar'})
            assert 'ix_ai_match_candidates_search_vector' in json.dumps(plan)
        versions = await asyncio.gather(*(projection.ingest(request.model_copy(update={'external_candidate_id': 'race', 'source_version': version})) for version in ('1', '2', '3')))
        assert len({item.candidate_id for item in versions}) == 3
        async with database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiMatchCandidate).where(AiMatchCandidate.tenant_id == tenant, AiMatchCandidate.external_candidate_id == 'race', AiMatchCandidate.is_active.is_(True))) == 1
        assert marker not in caplog.text
        with pytest.raises(ExecutionError) as unavailable:
            await MatchingService(Database(None), settings).match(query)
        assert unavailable.value.code == ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE
    finally:
        await database.close()
