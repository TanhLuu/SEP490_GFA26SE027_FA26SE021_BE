"""Model-specific derived vectors; no content or credential logging."""
from sqlalchemy import select
from sqlalchemy.dialects.postgresql import insert
from sqlalchemy.exc import SQLAlchemyError

from app.models import AiContextChunk, AiContextEmbedding
from app.features.execution.embeddings import create_embedding_service
from app.core.errors import ErrorCode, ExecutionError
from app.providers.capacity import admitted


class ContextEmbeddings:
    def __init__(self, database, settings):
        self.database, self.settings = database, settings

    async def store(self, model_id, model_identity, chunks, vectors):
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions.begin() as session:
                for chunk, vector in zip(chunks, vectors, strict=True):
                    await session.execute(insert(AiContextEmbedding).values(chunk_id=chunk, model_id=model_id,
                        model_identity=model_identity, embedding=vector).on_conflict_do_nothing(index_elements=["chunk_id", "model_id", "model_identity"]))
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None

    async def index_document(self, tenant, document):
        from app.features.entitlement.service import require_entitlement
        from app.features.execution.feature_scope import CHAT, ANALYSIS, feature_scope
        feature = None
        async with self.database.sessions() as session:
            for candidate in (CHAT, ANALYSIS):
                try:
                    await require_entitlement(session, tenant, capability=candidate)
                    feature = candidate
                    break
                except ExecutionError as error:
                    if error.code != ErrorCode.ENTITLEMENT_DENIED:
                        raise
            if feature is None:
                return  # Store the source without calling a model; a later authorized query can index it.
            chunks = (await session.execute(select(AiContextChunk.id, AiContextChunk.content).where(
                AiContextChunk.document_id == document).order_by(AiContextChunk.chunk_index))).all()
        batch_size = self.settings.rag_candidate_pool_size
        for start in range(0, len(chunks), batch_size):
            batch = chunks[start:start+batch_size]
            try:
                # Document indexing runs behind the upload; chat requests go first.
                with feature_scope(feature), admitted(tenant, background=True):
                    model, identity, vectors = await create_embedding_service(self.database, self.settings).embed_with_model(
                        tenant, [content for _, content in batch], with_identity=True)
            except ExecutionError as error:
                if error.code == ErrorCode.MODEL_NOT_CONFIGURED:
                    return  # Chat-only policy deliberately retains lexical retrieval.
                raise
            await self.store(model, identity, [chunk for chunk, _ in batch], vectors)
