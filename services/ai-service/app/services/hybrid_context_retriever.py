import time
from collections import OrderedDict

from sqlalchemy import Float, cast, func, select
from sqlalchemy.exc import SQLAlchemyError

from app.models import AiContextChunk, AiContextEmbedding
from app.models.context import ContextVectorType
from app.schemas.context import ContextHit
from app.services.context_embeddings import ContextEmbeddings
from app.services.embeddings import create_embedding_service
from app.services.errors import ErrorCode, ExecutionError
from app.services.postgres_context_retriever import PostgresContextRetriever


class QueryEmbeddingCache:
    """Recent query vectors per tenant, so a repeated query skips the embedding call.

    The vector keeps the model id and identity it was made with; search only compares it with chunk vectors of that
    same model, so a model change can never mix vector spaces. The chat call that follows still checks entitlement."""
    _entries: "OrderedDict[tuple, tuple[float, tuple]]" = OrderedDict()

    def __init__(self, settings):
        self.seconds = settings.query_embedding_cache_seconds
        self.limit = settings.query_embedding_cache_max_entries

    def get(self, tenant, query):
        entry = self._entries.get((tenant, query)) if self.seconds else None
        if entry is None:
            return None
        if entry[0] <= time.monotonic():
            self._entries.pop((tenant, query), None)
            return None
        return entry[1]

    def put(self, tenant, query, model, identity, vector):
        if not self.seconds:
            return
        self._entries[(tenant, query)] = (time.monotonic() + self.seconds, (model, identity, [vector]))
        self._entries.move_to_end((tenant, query))
        while len(self._entries) > self.limit:
            self._entries.popitem(last=False)


class HybridContextRetriever(PostgresContextRetriever):
    """Tenant-filtered pgvector search with model-specific lazy indexing for old chunks."""
    async def retrieve(self, request):
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions() as session:
                candidates = (await session.execute(self.statement(request, match_only=False,
                    limit=self.settings.rag_candidate_pool_size))).mappings().all()
            if not candidates:
                return ()
            embeddings = create_embedding_service(self.database, self.settings)
            cache = QueryEmbeddingCache(self.settings)
            cached = cache.get(request.tenant_id, request.query)
            if cached is not None:
                model, identity, query = cached
            else:
                try:
                    model, identity, query = await embeddings.embed_with_model(request.tenant_id, [request.query], with_identity=True)
                except ExecutionError as error:
                    if error.code == ErrorCode.MODEL_NOT_CONFIGURED:
                        return await super().retrieve(request)
                    raise
            async with self.database.sessions() as session:
                known = set((await session.scalars(select(AiContextEmbedding.chunk_id).where(
                    AiContextEmbedding.model_id == model, AiContextEmbedding.model_identity == identity, AiContextEmbedding.chunk_id.in_([row["chunk_id"] for row in candidates])))).all())
            missing = [row for row in candidates if row["chunk_id"] not in known]
            if missing:
                # Query and missing chunks are encoded in one call. If failover selects
                # another model, only vectors belonging to that model can participate.
                model, identity, batch = await embeddings.embed_with_model(request.tenant_id,
                    [request.query, *(row["content"] for row in missing)], with_identity=True)
                query = [batch[0]]
                await ContextEmbeddings(self.database, self.settings).store(model, identity,
                    [row["chunk_id"] for row in missing], batch[1:])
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
                AiContextChunk.document_id, AiContextChunk.chunk_index).limit(request.top_k or self.settings.rag_default_top_k)
            async with self.database.sessions() as session:
                rows = (await session.execute(statement)).mappings().all()
                return tuple(ContextHit(**row) for row in rows)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None
