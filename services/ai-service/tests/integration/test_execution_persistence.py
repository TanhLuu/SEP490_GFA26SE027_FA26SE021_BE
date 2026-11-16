import asyncio
from datetime import timedelta
from uuid import UUID, uuid4

import pytest
from sqlalchemy import func, select

from app.core.config import Settings
from app.db.base import utc_now
from app.db.session import Database
from app.models import AiContextChunk, AiContextDocument, AiContextSource, AiExecution, AiModel, AiProvider
from app.models.entitlement import AiEntitlementProjection
from app.features.knowledge.schemas import RetrievalRequest
from app.features.execution.schemas import ExecutionRequest, ExecutionResult, Message
from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.service import ExecutionService
from app.providers.model_selector import SelectedModel
from app.features.knowledge.postgres_context_retriever import PostgresContextRetriever


def test_it_ai_001_concurrent_claim_replay_conflict_and_tenant_partition(database_url):
    """IT-AI-001: Actual admission lock/partial unique index arbitrate retries across connections."""
    async def run():
        db = Database(database_url)
        try:
            now = utc_now()
            tenants = (uuid4(), uuid4())
            provider_id, model_id = uuid4(), uuid4()
            provider_code = "fixture_" + provider_id.hex
            async with db.sessions.begin() as session:
                session.add(AiProvider(id=provider_id, code=provider_code, display_name="Integration fixture", base_url=None))
                await session.flush()
                session.add(AiModel(id=model_id, provider_id=provider_id, code="fixture-model", display_name="Fixture", provider_model_name="fixture", model_kind="CHAT", context_window=2048, max_output_tokens=128))
                for tenant in tenants:
                    session.add(AiEntitlementProjection(tenant_id=tenant, capability_code="AI_ACCESS", is_entitled=True,
                        effective_from=now-timedelta(minutes=1), effective_until=now+timedelta(minutes=10),
                        source_subscription_id=uuid4(), source_plan_version_id=uuid4(), source_revision=1,
                        source_evaluated_at=now, ai_models=[{"provider_code": provider_code, "model_code": "fixture-model"}], ai_usage_limits=None))
            selection = SelectedModel(provider_id, model_id, "fixture", "http://127.0.0.1:1", 128, provider_code, "fixture-model")
            service = ExecutionService(db, None, None, Settings(_env_file=None, AI_ENVIRONMENT="Test"))
            request = ExecutionRequest(tenant_id=tenants[0], capability="assistant.answer", correlation_id="integration", idempotency_key=uuid4().hex, messages=(Message(role="user", content="Fixture question"),))
            results = await asyncio.gather(service._claim(request, selection, "a"*64), service._claim(request, selection, "a"*64))
            created = [x for x in results if isinstance(x, UUID)]
            replay = [x for x in results if isinstance(x, ExecutionResult)]
            assert len(created) == len(replay) == 1
            assert replay[0].duplicate and replay[0].execution_id == created[0]
            with pytest.raises(ExecutionError) as conflict:
                await service._claim(request, selection, "b"*64)
            assert conflict.value.code == ErrorCode.IDEMPOTENCY_CONFLICT
            other = await service._claim(request.model_copy(update={"tenant_id": tenants[1]}), selection, "a"*64)
            assert isinstance(other, UUID) and other != created[0]
            async with db.sessions() as session:
                assert await session.scalar(select(func.count()).select_from(AiExecution).where(AiExecution.idempotency_key == request.idempotency_key)) == 2
                assert (await session.get(AiExecution, created[0])).request_fingerprint == "a"*64
        finally:
            await db.close()
    asyncio.run(run())


def test_it_ai_002_retrieval_uses_only_active_unexpired_documents_in_requested_tenant(database_url):
    """IT-AI-002: Actual PostgreSQL full-text joins cannot reuse removed or foreign evidence."""
    async def run():
        db = Database(database_url)
        try:
            tenant, other = uuid4(), uuid4()
            source_id, document_id = uuid4(), uuid4()
            async with db.sessions.begin() as session:
                session.add(AiContextSource(id=source_id, tenant_id=tenant, source_type="fixture", external_source_id=uuid4().hex, display_name="Fixture"))
                await session.flush()
                session.add(AiContextDocument(id=document_id, source_id=source_id, external_document_id="doc", source_version="1", title="Evidence", content_sha256="a"*64))
                await session.flush()
                session.add(AiContextChunk(document_id=document_id, chunk_index=0, content="integrationevidence", content_sha256="b"*64))
            retriever = PostgresContextRetriever(db, Settings(_env_file=None, AI_ENVIRONMENT="Test"))
            request = RetrievalRequest(tenant_id=tenant, query="integrationevidence")
            assert len(await retriever.retrieve(request)) == 1
            assert await retriever.retrieve(request.model_copy(update={"tenant_id": other})) == ()
            async with db.sessions.begin() as session:
                (await session.get(AiContextDocument, document_id)).is_active = False
            assert await retriever.retrieve(request) == ()
            async with db.sessions.begin() as session:
                document = await session.get(AiContextDocument, document_id)
                document.is_active = True
                document.expires_at = utc_now()-timedelta(seconds=1)
            assert await retriever.retrieve(request) == ()
        finally:
            await db.close()
    asyncio.run(run())
