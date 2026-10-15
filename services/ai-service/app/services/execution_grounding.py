from dataclasses import dataclass, field
from app.schemas.execution import ContextCitation


@dataclass(frozen=True)
class ExecutionGrounding:
    """Trusted composition metadata, not fields accepted by ExecutionRequest."""
    context_fingerprint: str
    retrieved_chunk_count: int
    retrieval_query: str = field(repr=False)
    top_k: int
    source_types: tuple[str, ...] | None
    citations: tuple[ContextCitation, ...] = field(default=(), repr=False)
