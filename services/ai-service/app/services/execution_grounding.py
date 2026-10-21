from dataclasses import dataclass, field
from app.schemas.execution import ContextCitation
from app.schemas.context import ContextHit


@dataclass(frozen=True)
class ExecutionGrounding:
    """Trusted composition metadata, not fields accepted by ExecutionRequest."""
    context_fingerprint: str
    retrieved_chunk_count: int
    retrieval_query: str = field(repr=False)
    top_k: int
    source_types: tuple[str, ...] | None
    citations: tuple[ContextCitation, ...] = field(default=(), repr=False)
    evidence_text: str = field(default="", repr=False)
    evidence_passages: tuple[ContextHit, ...] = field(default=(), repr=False)
