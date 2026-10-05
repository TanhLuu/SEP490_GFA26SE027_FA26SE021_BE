from dataclasses import dataclass, field


@dataclass(frozen=True)
class ExecutionGrounding:
    """Trusted composition metadata, not fields accepted by ExecutionRequest."""
    context_fingerprint: str
    retrieved_chunk_count: int
    retrieval_query: str = field(repr=False)
    top_k: int
    source_types: tuple[str, ...] | None
