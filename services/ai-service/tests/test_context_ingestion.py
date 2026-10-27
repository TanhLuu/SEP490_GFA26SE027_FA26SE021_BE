import asyncio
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
from app.models import AiContextChunk, AiContextDocument, AiContextSource
from app.schemas.context import ContextIngestionRequest, RetrievalRequest
from app.services.context_chunker import chunk_content, normalize_content
from app.services.context_ingestion import ContextIngestionService
from app.services.errors import ErrorCode, ExecutionError
from app.services.postgres_context_retriever import PostgresContextRetriever
from conftest import migrate, test_database_url as database_url


async def test_context_ingestion_version_and_retention_workflow():
    url = database_url("context")
    migrate(url, "downgrade", "base")
    migrate(url)
    settings = Settings(AI_ENVIRONMENT="Test", AI_CONTEXT_MAX_DOCUMENT_CHARS=3000,
                        AI_CONTEXT_CHUNK_SIZE_CHARS=120, AI_CONTEXT_CHUNK_OVERLAP_CHARS=20)
    database = Database(url)
    ingestion, retrieval = ContextIngestionService(database, settings), PostgresContextRetriever(database, settings)
    tenant, other_tenant = uuid4(), uuid4()
    content = "  renewable solar collaboration\r\n" + "solar partnership opportunity details " * 20 + "\r  "
    request = ContextIngestionRequest(tenant_id=tenant, source_type="APPROVED_SNAPSHOT", external_source_id="source-a",
        external_document_id="document-a", source_version="v1", title="Approved context", content=content)
    try:
        normalized = normalize_content(content, settings)
        chunks = chunk_content(normalized, settings)
        assert chunks == chunk_content(normalized, settings) and len(chunks) > 1
        assert all(0 < len(chunk.content) <= 120 and chunk.content_sha256 == sha256(chunk.content.encode()).hexdigest() for chunk in chunks)
        assert all(left.content[-20:] == right.content[:20] for left, right in zip(chunks, chunks[1:]))
        result = await ingestion.ingest(request)
        assert result.chunk_count == len(chunks) and result.content_sha256 == sha256(normalized.encode()).hexdigest()
        replays = await asyncio.gather(*(ingestion.ingest(request) for _ in range(4)))
        assert all(item.duplicate and item.document_id == result.document_id for item in replays)
        async with database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiContextDocument)) == 1
            rows = (await session.scalars(select(AiContextChunk).where(AiContextChunk.document_id == result.document_id).order_by(AiContextChunk.chunk_index))).all()
            assert [row.content for row in rows] == [chunk.content for chunk in chunks]
            assert all(row.content_sha256 == sha256(row.content.encode()).hexdigest() and row.search_vector for row in rows)
            assert [row.chunk_index for row in rows] == list(range(len(chunks)))
        with pytest.raises(ExecutionError) as conflict:
            await ingestion.ingest(request.model_copy(update={"content":"different immutable version"}))
        assert conflict.value.code == ErrorCode.CONTEXT_VERSION_CONFLICT

        next_version = await ingestion.ingest(request.model_copy(update={"source_version":"v2", "content":"solar nextversion context"}))
        hits = await retrieval.retrieve(RetrievalRequest(tenant_id=tenant, query="solar"))
        assert hits and all(hit.document_id == next_version.document_id for hit in hits)
        old_replay = await ingestion.ingest(request)
        assert old_replay.duplicate  # An old replay cannot become current again.
        async with database.sessions() as session:
            assert not (await session.get(AiContextDocument, result.document_id)).is_active
            assert (await session.get(AiContextDocument, next_version.document_id)).is_active

        other = await ingestion.ingest(request.model_copy(update={"tenant_id":other_tenant, "content":"solar other tenant context"}))
        assert all(hit.source_id != other.source_id for hit in await retrieval.retrieve(RetrievalRequest(tenant_id=tenant,query="solar")))
        assert not await ingestion.deactivate_source(other_tenant, "APPROVED_SNAPSHOT", "nonexistent")
        assert await ingestion.deactivate_source(tenant, "APPROVED_SNAPSHOT", "source-a")
        assert await retrieval.retrieve(RetrievalRequest(tenant_id=tenant,query="solar")) == ()
        expired = await ingestion.ingest(request.model_copy(update={"external_source_id":"expired-source", "expires_at":utc_now()-timedelta(seconds=1)}))
        assert await retrieval.retrieve(RetrievalRequest(tenant_id=tenant,query="solar")) == ()
        async with database.sessions() as session:
            assert await session.get(AiContextDocument, expired.document_id) is not None
            assert await session.get(AiContextSource, result.source_id) is not None
            assert await session.scalar(select(func.count()).select_from(AiContextChunk)) > result.chunk_count

        for content, code in ((" "*5, ErrorCode.CONTEXT_INVALID_INPUT), ("x"*3001, ErrorCode.CONTEXT_DOCUMENT_TOO_LARGE),
                              ("bad\x00content", ErrorCode.CONTEXT_INVALID_INPUT), ("Authorization: Bearer synthetic-only", ErrorCode.CONTEXT_INVALID_INPUT),
                              ("-----BEGIN PRIVATE KEY-----", ErrorCode.CONTEXT_INVALID_INPUT)):
            with pytest.raises(ExecutionError) as failure:
                await ingestion.ingest(request.model_copy(update={"content":content, "source_version":"invalid"}))
            assert failure.value.code == code
        for options in ({"AI_CONTEXT_CHUNK_OVERLAP_CHARS":1200}, {"AI_RAG_DEFAULT_TOP_K":11}, {"AI_CONTEXT_MAX_DOCUMENT_CHARS":0}):
            with pytest.raises(ValidationError): Settings(**options)
        for content in ("x"*255, "longword"*100):
            edge = chunk_content(content, settings)
            assert all(len(item.content) <= 120 for item in edge)
        with pytest.raises(ValidationError):
            ContextIngestionRequest(**{**request.model_dump(), "authorization_token":"unsupported"})
        with pytest.raises(ValidationError):
            ContextIngestionRequest(**{**request.model_dump(), "expires_at":utc_now().replace(tzinfo=None)})
        with pytest.raises(IntegrityError):
            async with database.sessions.begin() as session:
                await session.execute(text("DELETE FROM ai_context_sources WHERE id=:id"), {"id":result.source_id})
        async with database.sessions() as session:
            assert await session.scalar(text("SELECT count(*) FROM pg_constraint c JOIN pg_class t ON c.conrelid=t.oid JOIN pg_namespace n ON t.relnamespace=n.oid WHERE n.nspname='public' AND c.contype='f' AND c.confrelid NOT IN (SELECT oid FROM pg_class WHERE relname LIKE 'ai_%')")) == 0
    finally:
        await database.close()
