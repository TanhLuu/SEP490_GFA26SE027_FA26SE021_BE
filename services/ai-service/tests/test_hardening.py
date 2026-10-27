import asyncio
import json
import logging
from datetime import timedelta
from uuid import uuid4
import httpx
import pytest
from pydantic import ValidationError
from sqlalchemy import func, select, update
from usage_policy_helpers import PolicySettings as Settings
from app.db.base import utc_now
from app.db.session import Database
from app.main import create_app
from app.models import AiContextChunk, AiContextDocument, AiContextSource, AiExecution, AiMatchCandidate, AiRecommendationResult
from app.schemas.context import ContextIngestionRequest
from app.schemas.execution import ExecutionRequest, Message
from app.schemas.matching import CandidateProjectionRequest, MatchRequest
from app.services.candidate_projection import CandidateProjectionService
from app.services.context_ingestion import ContextIngestionService
from app.services.errors import ErrorCode, ExecutionError
from app.services.execution_recovery import ExecutionRecovery
from app.services.execution_service import create_execution_service
from app.services.maintenance import ProjectionMaintenance, PurgeCounts
from app.services.recommendation_service import RecommendationService
from advisory_helpers import configure_provider, rows_json
from conftest import migrate, test_database_url as database_url
from controlled_provider import controlled_provider
from service_tokens import ServiceTokens

async def test_security_reliability_and_maintenance_hardening_workflow(tmp_path, caplog, capfd):
    caplog.set_level(logging.DEBUG)
    url = database_url('hardening')
    migrate(url, 'downgrade', 'base')
    migrate(url)
    keys = ServiceTokens(tmp_path / 'public.pem')
    settings = keys.settings(connection=url, AI_PROVIDER_MAX_CONCURRENCY=2, AI_PROVIDER_QUEUE_TIMEOUT_SECONDS=0.5, AI_PROVIDER_TIMEOUT_SECONDS=5, AI_INTERNAL_MAX_BODY_BYTES=2048, AI_EXECUTION_STALE_AFTER_SECONDS=30)
    database = Database(url)
    tenant, other = (uuid4(), uuid4())
    now = utc_now()
    old = now - timedelta(days=14)
    recovery = ExecutionRecovery(database, settings)
    stale, fresh, succeeded, failed, cancelled, null_started = [uuid4() for _ in range(6)]
    try:
        async with database.sessions.begin() as s:
            s.add_all((AiExecution(id=id, tenant_id=tenant, capability='hardening.metadata', correlation_id='hardening', status=status, started_at=start, completed_at=old + timedelta(seconds=1) if status in {'SUCCEEDED', 'FAILED', 'CANCELLED'} else None, error_code='preserved' if status == 'FAILED' else None) for id, status, start in ((stale, 'RUNNING', old), (fresh, 'RUNNING', now), (succeeded, 'SUCCEEDED', old), (failed, 'FAILED', old), (cancelled, 'CANCELLED', old), (null_started, 'RUNNING', None))))
        recovered = await asyncio.gather(recovery.recover_stale(), recovery.recover_stale())
        assert sorted(recovered) == [0, 1] and await recovery.recover_stale() == 0
        async with database.sessions() as s:
            row = await s.get(AiExecution, stale)
            assert row.status == 'FAILED' and row.error_code == ErrorCode.STALE_RECOVERED.value and (row.completed_at >= now)
            assert (await s.get(AiExecution, fresh)).status == 'RUNNING'
            assert (await s.get(AiExecution, succeeded)).status == 'SUCCEEDED'
            assert (await s.get(AiExecution, failed)).error_code == 'preserved'
            assert (await s.get(AiExecution, cancelled)).status == 'CANCELLED'
            assert (await s.get(AiExecution, null_started)).status == 'RUNNING'
        startup = AiExecution(tenant_id=tenant, capability='startup', correlation_id='startup', status='RUNNING', started_at=old)
        async with database.sessions.begin() as s:
            s.add(startup)
        app = create_app(settings)
        with controlled_provider('controlled hardening response', 'synthetic-failure') as provider:
            async with app.router.lifespan_context(app):
                db = app.state.database
                assert app.state.maintenance_task is None
                async with db.sessions() as s:
                    assert (await s.get(AiExecution, startup.id)).status == 'FAILED'
                assert len(provider.calls) == 0
                await configure_provider(db, provider, tenant, other)
                ingestion = ContextIngestionService(db, settings)
                context = ContextIngestionRequest(tenant_id=tenant, source_type='APPROVED', external_source_id='source', external_document_id='doc', source_version='v1', content='solar approved hardening evidence')
                current = await ingestion.ingest(context)
                token = keys.tenant_token(tenant)
                headers = {'Authorization': 'Bearer ' + token, 'X-Correlation-Id': 'hardening'}
                async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url='http://test') as client:
                    snapshot = await rows_json(db)
                    calls = len(provider.calls)
                    raw = json.dumps({**context.model_dump(mode='json'), 'content': 'oversized-sensitive-' + 'x' * 3000}).encode()
                    for length in (None, '1', str(len(raw))):

                        async def stream():
                            for start in range(0, len(raw), 200):
                                yield raw[start:start + 200]
                        response = await client.put('/internal/ai/context/documents', content=stream(), headers={**headers, 'Content-Type': 'application/json', **({'Content-Length': length} if length else {})})
                        assert response.status_code == 413 and response.json()['code'] == 'AI_REQUEST_TOO_LARGE'
                        assert 'oversized-sensitive-' not in response.text and response.headers['Cache-Control'] == 'no-store'
                    assert await rows_json(db) == snapshot and len(provider.calls) == calls
                    below = await client.put('/internal/ai/context/documents', json=context.model_dump(mode='json'), headers=headers)
                    assert below.status_code == 200 and below.json()['duplicate']
                    provider.mode = 'delay'
                    provider.delay_seconds = 0.06
                    services = [create_execution_service(db, settings) for _ in range(5)]
                    request = ExecutionRequest(tenant_id=tenant, capability='hardening.capacity', correlation_id='hardening', messages=[Message(role='user', content='transient input')])
                    results = await asyncio.gather(*(service.execute(request.model_copy(update={'idempotency_key': 'parallel-' + str(i)})) for i, service in enumerate(services)),return_exceptions=True)
                    assert provider.max_active == 2
                    assert any(not isinstance(r,Exception) and r.status=='SUCCEEDED' for r in results)
                    assert all((isinstance(r,ExecutionError) and r.code==ErrorCode.BUSY) or (not isinstance(r,Exception) and r.status=='SUCCEEDED') for r in results)
                    provider.mode = 'blocked'
                    provider.started.clear()
                    provider.release.clear()
                    occupied = [asyncio.create_task(services[i].execute(request.model_copy(update={'idempotency_key': 'occupied-' + str(i)}))) for i in range(2)]
                    for _ in range(200):
                        if provider.active == 2:
                            break
                        await asyncio.sleep(0.01)
                    assert provider.active == 2
                    body = {'tenant_id': str(tenant), 'user_message': 'Explain solar', 'retrieval_query': 'solar'}
                    capacity = await client.post('/internal/ai/assistant/answer', headers={**headers, 'Idempotency-Key': 'saturated'}, json=body)
                    assert capacity.status_code == 503 and capacity.json()['code'] == 'AI_BUSY'
                    assert capacity.headers['Cache-Control'] == 'no-store'
                    occupied[0].cancel()
                    with pytest.raises(asyncio.CancelledError):
                        await occupied[0]
                    provider.release.set()
                    assert (await occupied[1]).status == 'SUCCEEDED'
                    for _ in range(100):
                        if provider.active == 0:
                            break
                        await asyncio.sleep(0.01)
                    provider.mode = 'reject'
                    with pytest.raises(ExecutionError) as rejected:
                        await services[0].execute(request.model_copy(update={'idempotency_key': 'reject'}))
                    assert rejected.value.code == ErrorCode.REJECTED
                    provider.mode = 'timeout'
                    fast = create_execution_service(db, settings.model_copy(update={'provider_timeout_seconds': 0.1}))
                    with pytest.raises(ExecutionError) as timeout:
                        await fast.execute(request.model_copy(update={'idempotency_key': 'timeout'}))
                    assert timeout.value.code == ErrorCode.TIMEOUT
                    await asyncio.sleep(0.75)
                    provider.mode = 'delay'
                    restored = await asyncio.gather(*(services[i].execute(request.model_copy(update={'idempotency_key': 'restored-' + str(i)})) for i in range(2)))
                    assert all((r.status == 'SUCCEEDED' for r in restored)) and provider.max_active == 2
                    provider.mode = 'blocked'
                    provider.started.clear()
                    provider.release.clear()
                    late = asyncio.create_task(services[0].execute(request.model_copy(update={'idempotency_key': 'late'})))
                    assert await asyncio.to_thread(provider.started.wait, 2)
                    async with db.sessions.begin() as s:
                        await s.execute(update(AiExecution).where(AiExecution.idempotency_key == 'late').values(started_at=old))
                    assert await ExecutionRecovery(db, settings).recover_stale() == 1
                    provider.release.set()
                    with pytest.raises(ExecutionError) as late_failure:
                        await late
                    assert late_failure.value.code == ErrorCode.STALE_RECOVERED
                    async with db.sessions() as s:
                        row = await s.scalar(select(AiExecution).where(AiExecution.idempotency_key == 'late'))
                        assert row.status == 'FAILED' and row.error_code == ErrorCode.STALE_RECOVERED.value
                inactive = await ingestion.ingest(context.model_copy(update={'source_version': 'v2', 'content': 'solar new current'}))
                expired = await ingestion.ingest(context.model_copy(update={'external_source_id': 'expired', 'expires_at': old}))
                other_context = await ingestion.ingest(context.model_copy(update={'tenant_id': other}))
                projections = CandidateProjectionService(db, settings)
                candidate = CandidateProjectionRequest(tenant_id=tenant, candidate_type='COMPANY', external_candidate_id='referenced', source_version='v1', profile_text='solar matching profile')
                referenced = await projections.ingest(candidate)
                ranking = await RecommendationService(db, settings).recommend(MatchRequest(tenant_id=tenant, subject_type='NEED', external_subject_id='need', subject_version='v1', query_text='solar', owner_company_id=uuid4()))
                assert ranking.candidate_count == 1
                await projections.deactivate_candidate(tenant, 'referenced')
                unreferenced = await projections.ingest(candidate.model_copy(update={'external_candidate_id': 'unreferenced'}))
                await projections.deactivate_candidate(tenant, 'unreferenced')
                active = await projections.ingest(candidate.model_copy(update={'tenant_id': other, 'external_candidate_id': 'active'}))
                fresh_inactive = await projections.ingest(candidate.model_copy(update={'tenant_id': other, 'external_candidate_id': 'fresh'}))
                await projections.deactivate_candidate(other, 'fresh')
                async with db.sessions.begin() as s:
                    await s.execute(update(AiContextDocument).where(AiContextDocument.id.in_([current.document_id, expired.document_id, other_context.document_id])).values(updated_at=old, created_at=old))
                    await s.execute(update(AiMatchCandidate).where(AiMatchCandidate.id.in_([referenced.candidate_id, unreferenced.candidate_id, active.candidate_id])).values(updated_at=old, created_at=old))
                eligible_chunks = 0
                async with db.sessions() as s:
                    eligible_chunks = await s.scalar(select(func.count()).select_from(AiContextChunk).where(AiContextChunk.document_id.in_([current.document_id, expired.document_id])))
                history_tables = ['ai_executions', 'ai_recommendation_runs', 'ai_recommendation_results', 'ai_recommendation_explanations', 'ai_engagement_analyses']
                history = await rows_json(db, history_tables)
                calls = len(provider.calls)
                enabled = settings.model_copy(update={'maintenance_enabled': True, 'projection_purge_after_days': 7})
                assert await ProjectionMaintenance(db, settings.model_copy(update={'projection_purge_after_days': 7})).purge_obsolete() == PurgeCounts()
                assert await ProjectionMaintenance(db, enabled.model_copy(update={'projection_purge_after_days': 0})).purge_obsolete() == PurgeCounts()
                purge = ProjectionMaintenance(db, enabled)
                results = await asyncio.gather(purge.purge_obsolete(), purge.purge_obsolete())
                assert sum((r.context_documents_deleted for r in results)) == 2
                assert sum((r.context_chunks_deleted for r in results)) == eligible_chunks
                assert sum((r.candidates_deleted for r in results)) == 1
                assert await purge.purge_obsolete() == PurgeCounts()
                async with db.sessions() as s:
                    assert await s.get(AiContextDocument, current.document_id) is None and await s.get(AiContextDocument, expired.document_id) is None
                    assert await s.get(AiContextDocument, inactive.document_id) is not None and await s.get(AiContextDocument, other_context.document_id) is not None
                    assert await s.get(AiContextSource, current.source_id) is not None
                    assert await s.get(AiMatchCandidate, unreferenced.candidate_id) is None
                    for id in [referenced.candidate_id, active.candidate_id, fresh_inactive.candidate_id]:
                        assert await s.get(AiMatchCandidate, id) is not None
                    assert await s.scalar(select(func.count()).select_from(AiRecommendationResult)) == 1
                assert await rows_json(db, history_tables) == history and len(provider.calls) == calls
            enabled_app = create_app(settings.model_copy(update={'maintenance_enabled': True, 'maintenance_interval_seconds': 1}))
            maintenance_done = asyncio.Event()

            class CycleObserver(logging.Handler):

                def emit(self, record):
                    if record.getMessage().startswith('maintenance_completed'):
                        maintenance_done.set()
            logging.getLogger('bizconnect.ai').addHandler(CycleObserver())
            async with enabled_app.router.lifespan_context(enabled_app):
                task = enabled_app.state.maintenance_task
                assert task is not None and (not task.done())
                periodic = AiExecution(tenant_id=tenant, capability='periodic', correlation_id='periodic', status='RUNNING', started_at=old)
                async with enabled_app.state.database.sessions.begin() as s:
                    s.add(periodic)
                for _ in range(100):
                    async with enabled_app.state.database.sessions() as s:
                        if (await s.get(AiExecution, periodic.id)).status == 'FAILED':
                            break
                    await asyncio.sleep(0.03)
                async with enabled_app.state.database.sessions() as s:
                    assert (await s.get(AiExecution, periodic.id)).error_code == ErrorCode.STALE_RECOVERED.value
                await asyncio.wait_for(maintenance_done.wait(), 3)
            assert task.done() and task.cancelled()
            outage = create_app(settings.model_copy(update={'connection_string': __import__('pydantic').SecretStr('postgresql+asyncpg://ai_user:local_test_placeholder@127.0.0.1:1/ai_test_hardening')}))
            async with outage.router.lifespan_context(outage):
                async with httpx.AsyncClient(transport=httpx.ASGITransport(app=outage), base_url='http://test') as c:
                    assert (await c.get('/health')).status_code == 200 and (await c.get('/health/ready')).status_code == 503
            logs = caplog.text + capfd.readouterr().err
            assert 'maintenance_completed' in logs
            assert 'local_test_placeholder' not in logs and token not in logs
            assert all((s not in logs for s in ['transient input', 'controlled hardening response', 'oversized-sensitive-']))
        from usage_policy_helpers import policy
        with pytest.raises(ValidationError): policy(model_max_concurrency=0)
        for invalid in ({'AI_INTERNAL_MAX_BODY_BYTES': 0}, {'AI_EXECUTION_STALE_AFTER_SECONDS': 29}, {'AI_MAINTENANCE_INTERVAL_SECONDS': 0}, {'AI_PROJECTION_PURGE_AFTER_DAYS': -1}):
            with pytest.raises(ValidationError):
                Settings(**invalid)
    finally:
        await database.close()
