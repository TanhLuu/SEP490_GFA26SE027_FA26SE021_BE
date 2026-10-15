from sqlalchemy import func, literal_column, or_, select
from sqlalchemy.exc import SQLAlchemyError

from app.core.config import Settings
from app.db.session import Database
from app.models import AiContextChunk, AiContextDocument, AiContextSource
from app.schemas.context import ContextHit, RetrievalRequest
from app.services.errors import ErrorCode, ExecutionError


class PostgresContextRetriever:
    def __init__(self, database: Database, settings: Settings):
        self.database, self.settings = database, settings

    def statement(self, request: RetrievalRequest, *, match_only=True, limit=None):
        top_k = request.top_k if request.top_k is not None else self.settings.rag_default_top_k
        if top_k > self.settings.rag_max_top_k:
            raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
        # Only the fixed built-in configuration is literal. Query text, source
        # categories, tenant and limits are bound parameters, never SQL fragments.
        query = func.plainto_tsquery(literal_column("'simple'::regconfig"), request.query)
        score = func.ts_rank_cd(AiContextChunk.search_vector, query).label("score")
        statement = select(
            AiContextChunk.id.label("chunk_id"), AiContextChunk.document_id,
            AiContextDocument.source_id, AiContextSource.source_type,
            AiContextSource.external_source_id, AiContextDocument.external_document_id,
            AiContextDocument.source_version, AiContextDocument.title,
            AiContextChunk.chunk_index, AiContextChunk.content,
            AiContextChunk.content_sha256, score,
        ).join(AiContextDocument, AiContextChunk.document_id == AiContextDocument.id).join(
            AiContextSource, AiContextDocument.source_id == AiContextSource.id,
        ).where(
            AiContextSource.tenant_id == request.tenant_id,
            AiContextSource.is_active.is_(True), AiContextDocument.is_active.is_(True),
            or_(AiContextDocument.expires_at.is_(None), AiContextDocument.expires_at > func.now()),
            *([AiContextChunk.search_vector.op("@@")(query)] if match_only else []),
        )
        if request.source_types is not None:
            statement = statement.where(AiContextSource.source_type.in_(request.source_types))
        if request.external_source_ids is not None:
            statement = statement.where(AiContextSource.external_source_id.in_(request.external_source_ids))
        if self.settings.association_document_source_type:
            # Only Company can supply its approved ACTIVE metadata allowlist.
            # Other existing callers do not implicitly gain access to uploaded documents.
            statement = statement.where(or_(AiContextSource.source_type != self.settings.association_document_source_type,
                AiContextDocument.external_document_id.in_(request.association_document_ids or ())))
        return statement.order_by(score.desc(), AiContextDocument.id, AiContextChunk.chunk_index).limit(limit or top_k)

    async def retrieve(self, request: RetrievalRequest) -> tuple[ContextHit, ...]:
        statement = self.statement(request)
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions() as session:
                rows = (await session.execute(statement)).mappings().all()
                return tuple(ContextHit(**row) for row in rows)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None
