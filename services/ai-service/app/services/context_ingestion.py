from hashlib import sha256
from uuid import UUID, uuid4

from sqlalchemy import func, select, update
from sqlalchemy.dialects.postgresql import insert
from sqlalchemy.exc import SQLAlchemyError

from app.core.config import Settings
from app.db.base import utc_now
from app.db.session import Database
from app.models import AiContextChunk, AiContextDocument, AiContextSource
from app.schemas.context import ContextIngestionRequest, IngestionResult
from app.services.context_chunker import chunk_content, normalize_content
from app.services.errors import ErrorCode, ExecutionError


class ContextIngestionService:
    """Internal approved projection ingestion; no cross-service fetching or auth."""
    def __init__(self, database: Database, settings: Settings):
        self.database, self.settings = database, settings

    async def ingest(self, request: ContextIngestionRequest) -> IngestionResult:
        content = normalize_content(request.content, self.settings)
        fingerprint = sha256(content.encode("utf-8")).hexdigest()
        chunks = chunk_content(content, self.settings)
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions.begin() as session:
                await session.execute(insert(AiContextSource).values(
                    id=uuid4(), tenant_id=request.tenant_id, source_type=request.source_type,
                    external_source_id=request.external_source_id,
                ).on_conflict_do_nothing(index_elements=["tenant_id", "source_type", "external_source_id"]))
                # The source lock serializes first/repeated/new-version ingestion
                # and deactivation. A replay of an old version never reactivates it.
                source = await session.scalar(select(AiContextSource).where(
                    AiContextSource.tenant_id == request.tenant_id,
                    AiContextSource.source_type == request.source_type,
                    AiContextSource.external_source_id == request.external_source_id,
                ).with_for_update())
                existing = await session.scalar(select(AiContextDocument).where(
                    AiContextDocument.source_id == source.id,
                    AiContextDocument.external_document_id == request.external_document_id,
                    AiContextDocument.source_version == request.source_version,
                ))
                if existing is not None:
                    if existing.content_sha256 != fingerprint:
                        raise ExecutionError(ErrorCode.CONTEXT_VERSION_CONFLICT)
                    count = await session.scalar(select(func.count()).select_from(AiContextChunk).where(AiContextChunk.document_id == existing.id))
                    return IngestionResult(source.id, existing.id, count, fingerprint, True)
                await session.execute(update(AiContextDocument).where(
                    AiContextDocument.source_id == source.id,
                    AiContextDocument.external_document_id == request.external_document_id,
                    AiContextDocument.is_active.is_(True),
                ).values(is_active=False, updated_at=utc_now()))
                document = AiContextDocument(source_id=source.id, external_document_id=request.external_document_id,
                    source_version=request.source_version, title=request.title,
                    content_sha256=fingerprint, expires_at=request.expires_at)
                session.add(document)
                await session.flush()
                session.add_all([AiContextChunk(document_id=document.id, chunk_index=index,
                    content=chunk.content, content_sha256=chunk.content_sha256,
                    character_count=chunk.character_count, token_estimate=chunk.token_estimate)
                    for index, chunk in enumerate(chunks)])
                source.updated_at = utc_now()
                return IngestionResult(source.id, document.id, len(chunks), fingerprint)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None

    async def deactivate_source(self, tenant_id: UUID, source_type: str, external_source_id: str) -> bool:
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions.begin() as session:
                source = await session.scalar(select(AiContextSource).where(
                    AiContextSource.tenant_id == tenant_id, AiContextSource.source_type == source_type,
                    AiContextSource.external_source_id == external_source_id,
                ).with_for_update())
                if source is None:
                    return False
                source.is_active, source.updated_at = False, utc_now()
                return True
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None
