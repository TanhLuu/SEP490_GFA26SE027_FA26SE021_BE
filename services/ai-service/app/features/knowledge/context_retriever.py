from typing import Protocol

from app.features.knowledge.schemas import ContextHit, RetrievalRequest


class ContextRetriever(Protocol):
    """Normalized internal retrieval port; no ORM objects escape this boundary."""
    async def retrieve(self, request: RetrievalRequest) -> tuple[ContextHit, ...]: ...
