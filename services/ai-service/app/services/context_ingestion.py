from hashlib import sha256
from uuid import UUID, uuid4

from sqlalchemy import delete, func, select, update
from sqlalchemy.dialects.postgresql import insert
from sqlalchemy.exc import SQLAlchemyError

from app.core.config import Settings
from app.db.base import utc_now
from app.db.session import Database
from app.models import AiContextChunk, AiContextDocument, AiContextSource
from app.schemas.context import ContextIngestionRequest, IngestionResult
from app.services.context_chunker import chunk_content, chunk_structured, normalize_content
from app.services.errors import ErrorCode, ExecutionError


OWNER_SOURCE_TYPES = frozenset({"COMPANY_PUBLIC_PROFILE", "ASSOCIATION_PROFILE"})
# Version of a deleted association document's tombstone; above any version Company can send (int32 counter).
PURGED_VERSION = str(2 ** 62)


class ContextIngestionService:
    """Internal approved projection ingestion; no cross-service fetching or auth."""
    def __init__(self, database: Database, settings: Settings):
        self.database, self.settings = database, settings

    def chunks(self, request, content):
        # Association documents are long, structured texts: chunk by section with the document/article path.
        if request.source_type == self.settings.association_document_source_type:
            return chunk_structured(content, request.title, self.settings)
        return chunk_content(content, self.settings)

    async def ingest(self, request: ContextIngestionRequest) -> IngestionResult:
        if request.source_type in OWNER_SOURCE_TYPES:
            raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
        content = normalize_content(request.content, self.settings)
        fingerprint = sha256(content.encode("utf-8")).hexdigest()
        chunks = self.chunks(request, content)
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions.begin() as session:
                result = await self.ingest_in_session(session, request, fingerprint, chunks)
            if request.source_type == self.settings.association_document_source_type:
                from app.services.context_embeddings import ContextEmbeddings
                await ContextEmbeddings(self.database, self.settings).index_document(request.tenant_id, result.document_id)
            return result
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None

    async def ingest_in_session(self, session, request, fingerprint=None, chunks=None):
        content = normalize_content(request.content, self.settings)
        fingerprint = fingerprint or sha256(content.encode("utf-8")).hexdigest()
        chunks = chunks or self.chunks(request, content)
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
        if request.source_type == self.settings.association_document_source_type:
            versions = (await session.scalars(select(AiContextDocument.source_version).where(
                AiContextDocument.source_id == source.id, AiContextDocument.external_document_id == request.external_document_id))).all()
            try:
                incoming = int(request.source_version)
                if incoming <= 0 or versions and incoming <= max(int(value) for value in versions):
                    raise ValueError
            except (TypeError, ValueError):
                raise ExecutionError(ErrorCode.CONTEXT_VERSION_CONFLICT) from None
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

    async def set_document_active(self, tenant_id, source_type, external_source_id, external_document_id, source_version, active):
        if source_type in OWNER_SOURCE_TYPES or not self.database.sessions:
            raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
        try:
            async with self.database.sessions.begin() as session:
                source = await session.scalar(select(AiContextSource).where(
                    AiContextSource.tenant_id == tenant_id, AiContextSource.source_type == source_type,
                    AiContextSource.external_source_id == external_source_id).with_for_update())
                if source is None:
                    raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
                documents = (await session.scalars(select(AiContextDocument).where(
                    AiContextDocument.source_id == source.id,
                    AiContextDocument.external_document_id == external_document_id))).all()
                target = next((item for item in documents if item.source_version == source_version), None)
                if target is None:
                    raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
                if source_type == self.settings.association_document_source_type:
                    if int(source_version) != max(int(item.source_version) for item in documents):
                        raise ExecutionError(ErrorCode.CONTEXT_VERSION_CONFLICT)
                if active:
                    for item in documents:
                        if item.id != target.id:
                            item.is_active = False
                    await session.flush()
                    source.is_active = True
                target.is_active = active
                target.updated_at = source.updated_at = utc_now()
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None

    async def purge_document(self, tenant_id: UUID, source_type: str, external_source_id: str, external_document_id: str) -> int:
        """Permanently removes every version of one association document: its chunks, their vectors (cascade) and
        the document rows. Other documents of the source stay untouched. Returns the number of versions removed.

        A tombstone takes their place: an inactive row without content or chunks whose version is above any real
        one. Ingestion requires a higher version than the stored ones, so an upload still running when the
        document was deleted can never write it back. The source row lock serializes purge and ingestion, so
        either the upload lands first and is removed here, or it arrives later and is refused. Idempotent."""
        if source_type != self.settings.association_document_source_type or not self.database.sessions:
            raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
        try:
            async with self.database.sessions.begin() as session:
                await session.execute(insert(AiContextSource).values(
                    id=uuid4(), tenant_id=tenant_id, source_type=source_type, external_source_id=external_source_id,
                ).on_conflict_do_nothing(index_elements=["tenant_id", "source_type", "external_source_id"]))
                source = await session.scalar(select(AiContextSource).where(
                    AiContextSource.tenant_id == tenant_id, AiContextSource.source_type == source_type,
                    AiContextSource.external_source_id == external_source_id).with_for_update())
                rows = (await session.execute(select(AiContextDocument.id, AiContextDocument.source_version).where(
                    AiContextDocument.source_id == source.id,
                    AiContextDocument.external_document_id == external_document_id))).all()
                documents = [row.id for row in rows if row.source_version != PURGED_VERSION]
                if documents:
                    await session.execute(delete(AiContextChunk).where(AiContextChunk.document_id.in_(documents)))
                    await session.execute(delete(AiContextDocument).where(AiContextDocument.id.in_(documents)))
                if len(documents) == len(rows):
                    session.add(AiContextDocument(source_id=source.id, external_document_id=external_document_id,
                        source_version=PURGED_VERSION, title=None, content_sha256=sha256(b"").hexdigest(), is_active=False))
                source.updated_at = utc_now()
                from app.models.usage_policy import AiSharedAnswer
                await session.execute(delete(AiSharedAnswer).where(AiSharedAnswer.tenant_id == tenant_id))
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None
        # Cached answers are keyed by the documents they used, so they could not be served again anyway;
        # dropping them also frees the removed text from memory at once.
        from app.services.assistant_cache import AssistantAnswerCache
        AssistantAnswerCache.clear()
        from app.services.redis_cache import cache_for
        cache = cache_for(self.database)
        if cache is not None:
            if not await cache.purge(tenant_id):
                # Keep the durable tombstone; Company exposes retry-delete instead of false success.
                raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE)
        return len(documents)

    async def deactivate_source(self, tenant_id: UUID, source_type: str, external_source_id: str) -> bool:
        if source_type in OWNER_SOURCE_TYPES:
            raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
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
