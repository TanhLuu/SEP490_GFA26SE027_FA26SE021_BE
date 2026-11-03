"""Reload evidence for a rewrite, never trust old assistant prose as a fact source."""
from sqlalchemy import and_, or_
from sqlalchemy.exc import SQLAlchemyError

from app.models import AiContextChunk, AiContextDocument, AiContextSource
from app.features.knowledge.schemas import ContextHit, RetrievalRequest
from app.features.knowledge.postgres_context_retriever import PostgresContextRetriever
from app.core.errors import ErrorCode, ExecutionError


async def fresh_previous_evidence(database, settings, request, history):
    previous = next((row for row in history if row.role == 'ASSISTANT' and row.citations), None)
    citations = previous.citations if previous else ()
    if not citations or len(citations) > settings.rag_max_top_k:
        return None
    filters = []
    for citation in citations:
        if not citation.get('excerpt'):
            return None
        filters.append(and_(AiContextSource.source_type == citation['source_type'],
            AiContextSource.external_source_id == citation['external_source_id'],
            AiContextDocument.external_document_id == citation['external_document_id'],
            AiContextDocument.source_version == citation['source_version'],
            AiContextChunk.content.startswith(citation['excerpt'], autoescape=True)))
    retrieval = RetrievalRequest(tenant_id=request.tenant_id, query=request.retrieval_query,
        source_types=request.source_types, external_source_ids=request.external_source_ids,
        association_document_ids=request.association_document_ids)
    # The normal statement enforces current tenant, allowlist, ACTIVE and expiry.
    statement = PostgresContextRetriever(database, settings).statement(retrieval, match_only=False).where(
        or_(*filters)).order_by(None).order_by(AiContextDocument.id, AiContextChunk.chunk_index).limit(len(citations) + 1)
    try:
        async with database.sessions() as session:
            hits = tuple(ContextHit(**row) for row in (await session.execute(statement)).mappings().all())
    except SQLAlchemyError:
        raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None
    # Never silently reuse only part of a changed/removed evidence set.
    if len(hits) != len(citations):
        return None
    return hits
