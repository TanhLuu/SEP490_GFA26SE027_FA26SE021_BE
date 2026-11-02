"""Vectors of match units: computed once per unit and model, reused across rankings and candidate versions."""
from sqlalchemy.dialects.postgresql import insert
from sqlalchemy.exc import SQLAlchemyError

from app.models import AiMatchUnitEmbedding
from app.features.execution.embeddings import create_embedding_service
from app.core.errors import ErrorCode, ExecutionError
from app.providers.capacity import admitted

# The embedding call accepts 32 texts; one slot stays free for the query in a mixed batch.
BATCH_SIZE = 31


class MatchUnitEmbeddings:
    def __init__(self, database, settings):
        self.database, self.settings = database, settings

    async def store(self, model_id, model_identity, units, vectors):
        try:
            async with self.database.sessions.begin() as session:
                for unit, vector in zip(units, vectors, strict=True):
                    await session.execute(insert(AiMatchUnitEmbedding).values(unit_id=unit, model_id=model_id,
                        model_identity=model_identity, embedding=vector).on_conflict_do_nothing(
                        index_elements=["unit_id", "model_id", "model_identity"]))
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE) from None

    async def embed(self, tenant, units: list[tuple], *, required_identity=None) -> tuple | None:
        """Embeds (unit_id, content) pairs in batches; returns the model identity used, None without a model."""
        selected = None
        for start in range(0, len(units), BATCH_SIZE):
            batch = units[start:start + BATCH_SIZE]
            try:
                with admitted(tenant, background=True):  # B2B post indexing; chat requests go first.
                    model, identity, vectors = await create_embedding_service(self.database, self.settings).embed_with_model(
                        tenant, [content for _, content in batch], with_identity=True)
            except ExecutionError as error:
                if error.code == ErrorCode.MODEL_NOT_CONFIGURED:
                    return None
                raise
            await self.store(model, identity, [unit for unit, _ in batch], vectors)
            if required_identity is not None and (model, identity) != required_identity:
                raise ExecutionError(ErrorCode.MATCH_INDEXING_IN_PROGRESS)
            selected = (model, identity)
        return selected
