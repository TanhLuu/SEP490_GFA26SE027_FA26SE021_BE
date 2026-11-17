from sqlalchemy import func, literal_column, or_, select
from sqlalchemy.exc import SQLAlchemyError

from app.core.config import Settings
from app.db.session import Database
from app.models import AiContextChunk, AiContextDocument, AiContextSource
from app.features.knowledge.schemas import ContextHit, RetrievalRequest
from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.assistant_evidence import question_terms
import re


def lexical_expression(query: str) -> str:
    """tsquery for association documents. Vietnamese words are mostly two syllables ("hội viên", "gia hạn"), so
    single syllables match almost every chunk; adjacent pairs ("hội <-> viên") carry the meaning instead. Terms with
    digits (codes, amounts, dates) stay on their own. A question with one meaningful term searches that term.
    Terms come from `question_terms` (letters/digits only), so no tsquery operator can come from the query text."""
    words = question_terms(query)[:64]
    if len(words) <= 1:
        return " | ".join(words)
    phrases = list(dict.fromkeys(f"{first} <-> {second}" for first, second in zip(words, words[1:])))
    numbers = [word for word in words if any(char.isdigit() for char in word)]
    # English labels in tables need word matches as well as adjacent phrases:
    # a translated query can say "lead group member" while a cell says Leader.
    # Prefixes are built solely from tokenized letters, never user tsquery code.
    from app.features.assistant.assistant_language import answer_language
    english=[]
    if answer_language(query)=='en':
        stop={'what','which','where','when','does','have','this','that','with','from','into','please','according','there','their'}
        english=list(dict.fromkeys(word+':*' for word in words if re.fullmatch(r'[a-z]{4,}',word) and word not in stop))
    return " | ".join([*phrases, *numbers, *english])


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
        if self.settings.association_document_source_type in (request.source_types or ()):
            expression = lexical_expression(request.query)
            if expression:
                query = func.to_tsquery(literal_column("'simple'::regconfig"), expression)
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
