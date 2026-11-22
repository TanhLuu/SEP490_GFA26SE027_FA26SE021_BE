import asyncio
import time
from collections import OrderedDict

from sqlalchemy import Float, cast, func, select
from sqlalchemy.exc import SQLAlchemyError

from app.models import AiContextChunk, AiContextEmbedding
from app.models.context import ContextVectorType
from app.features.knowledge.schemas import ContextHit
from app.features.execution.embeddings import create_embedding_service
from app.core.errors import ErrorCode, ExecutionError
from app.features.knowledge.postgres_context_retriever import PostgresContextRetriever
from app.features.knowledge.retrieval_ranking import fuse_hits
from app.features.assistant.assistant_grounding import rank_passages
from app.features.knowledge.context_embeddings import ContextEmbeddings
from app.features.execution.feature_scope import current_feature


class QueryEmbeddingCache:
    """Recent query vectors per tenant, so a repeated query skips the embedding call.

    The vector keeps the model id and identity it was made with; search only compares it with chunk vectors of that
    same model, so a model change can never mix vector spaces. The chat call that follows still checks entitlement."""
    _entries: "OrderedDict[tuple, tuple[float, tuple]]" = OrderedDict()

    def __init__(self, settings):
        self.seconds = settings.query_embedding_cache_seconds
        self.limit = settings.query_embedding_cache_max_entries

    def get(self, tenant, query):
        entry = self._entries.get((tenant, current_feature(), query)) if self.seconds else None
        if entry is None:
            return None
        if entry[0] <= time.monotonic():
            self._entries.pop((tenant, current_feature(), query), None)
            return None
        return entry[1]

    def put(self, tenant, query, model, identity, vector):
        if not self.seconds:
            return
        self._entries[(tenant, current_feature(), query)] = (time.monotonic() + self.seconds, (model, identity, [vector]))
        self._entries.move_to_end((tenant, current_feature(), query))
        while len(self._entries) > self.limit:
            self._entries.popitem(last=False)


class HybridContextRetriever(PostgresContextRetriever):
    """Association documents use pre-indexed rank fusion; legacy profile callers keep lazy indexing."""
    async def retrieve(self, request):
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE)
        try:
            association_only = bool(request.source_types) and set(request.source_types) == {self.settings.association_document_source_type}
            embeddings = create_embedding_service(self.database, self.settings)
            cache = QueryEmbeddingCache(self.settings)

            async def lexical():
                async with self.database.sessions() as session:
                    return (await session.execute(self.statement(request, match_only=association_only,
                        limit=self.settings.rag_candidate_pool_size))).mappings().all()

            async def embed_query():
                # Distributed embedding cache validates the current model policy before reuse.
                # The older local cache remains only for deployments with Redis disabled.
                distributed = getattr(self.database, 'redis_cache', None)
                cached = None if distributed is not None and distributed.enabled else cache.get(request.tenant_id, request.query)
                return cached if cached is not None else await embeddings.embed_with_model(
                    request.tenant_id, [request.query], with_identity=True)

            async def embed_if_usable():
                # Same filters as the search itself: this tenant, allowed documents, active, not expired.
                # With nothing the question could use, no embedding is requested at all.
                async with self.database.sessions() as session:
                    usable = (await session.execute(self.statement(request, match_only=False).with_only_columns(
                        AiContextChunk.id).order_by(None).limit(1))).mappings().all()
                return await embed_query() if usable else None

            if association_only:
                # Keyword search runs alongside the (filtered) query embedding, saving a round trip.
                candidates, embedded = await asyncio.gather(lexical(), embed_if_usable(), return_exceptions=True)
                if isinstance(candidates, BaseException):
                    raise candidates
                if embedded is None:
                    return ()
            else:
                candidates, embedded = await lexical(), None
                if not candidates:
                    return ()
            try:
                if embedded is None:
                    embedded = await embed_query()
                elif isinstance(embedded, BaseException):
                    raise embedded
                model, identity, query = embedded
            except ExecutionError as error:
                if error.code == ErrorCode.MODEL_NOT_CONFIGURED:
                    return await super().retrieve(request)
                raise
            if not association_only:
                async with self.database.sessions() as session:
                    known = set((await session.scalars(select(AiContextEmbedding.chunk_id).where(
                        AiContextEmbedding.model_id == model, AiContextEmbedding.model_identity == identity,
                        AiContextEmbedding.chunk_id.in_([row["chunk_id"] for row in candidates])))).all())
                missing = [row for row in candidates if row["chunk_id"] not in known]
                if missing:
                    model, identity, batch = await embeddings.embed_with_model(request.tenant_id,
                        [request.query, *(row["content"] for row in missing)], with_identity=True)
                    query = [batch[0]]
                    await ContextEmbeddings(self.database, self.settings).store(model, identity,
                        [row["chunk_id"] for row in missing], batch[1:])
            if getattr(self.database, 'redis_cache', None) is None or not self.database.redis_cache.enabled:
                cache.put(request.tenant_id, request.query, model, identity, query[0])
            # pgvector cosine distance is a scalar, not another vector. Declare
            # its SQL type so arithmetic/threshold binds do not use vector encoding.
            distance = AiContextEmbedding.embedding.op("<=>", return_type=Float())(cast(query[0], ContextVectorType()))
            base = self.statement(request, match_only=False).order_by(None).limit(None)
            columns = [column for column in base.selected_columns if column.key != "score"]
            statement = base.with_only_columns(*columns, (1 - distance).label("score")).join(
                AiContextEmbedding, AiContextEmbedding.chunk_id == AiContextChunk.id).where(
                AiContextEmbedding.model_id == model, AiContextEmbedding.model_identity == identity, func.vector_dims(AiContextEmbedding.embedding) == len(query[0]),
                1 - distance >= self.settings.rag_semantic_min_score).order_by(distance,
                AiContextChunk.document_id, AiContextChunk.chunk_index).limit(self.settings.rag_candidate_pool_size)
            async with self.database.sessions() as session:
                rows = (await session.execute(statement)).mappings().all()
                if not association_only:
                    return tuple(ContextHit(**row) for row in rows[:request.top_k or self.settings.rag_default_top_k])
                pool = fuse_hits(tuple(ContextHit(**row) for row in candidates),
                    tuple(ContextHit(**row) for row in rows), 2 * self.settings.rag_candidate_pool_size)
                return rank_passages(pool, request.query, request.top_k or self.settings.rag_default_top_k)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None
