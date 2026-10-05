"""Deterministic bounded character chunks; estimates are not provider tokens."""
from dataclasses import dataclass, field
from hashlib import sha256
import re

from app.core.config import Settings
from app.services.errors import ErrorCode, ExecutionError

# A narrow rejection guard, not a complete DLP system. Integration owners must
# supply approved/minimized projection text, never arbitrary source object dumps.
_FORBIDDEN = re.compile(
    r"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----|"
    r"\b(?:sk-(?:proj-|ant-)?[A-Za-z0-9_-]{20,}|AIza[A-Za-z0-9_-]{30,})\b|"
    r"\beyJ[A-Za-z0-9_-]+\.eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\b|"
    r"\bAuthorization\s*:\s*\S+|\bBearer\s+\S+|"
    r"\b(?:password|api[_ -]?key|client[_ -]?secret)\s*[:=]\s*\S+",
    re.IGNORECASE,
)


@dataclass(frozen=True)
class Chunk:
    content: str = field(repr=False)
    content_sha256: str
    character_count: int
    token_estimate: int


def normalize_content(content: str, settings: Settings) -> str:
    if "\x00" in content:
        raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
    normalized = content.replace("\r\n", "\n").replace("\r", "\n").strip()
    if not normalized:
        raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
    if len(normalized) > settings.context_max_document_chars:
        raise ExecutionError(ErrorCode.CONTEXT_DOCUMENT_TOO_LARGE)
    if _FORBIDDEN.search(normalized):
        raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
    return normalized


def chunk_content(normalized: str, settings: Settings) -> tuple[Chunk, ...]:
    chunks, start = [], 0
    size, overlap = settings.context_chunk_size_chars, settings.context_chunk_overlap_chars
    while start < len(normalized):
        end = min(start + size, len(normalized))
        if end < len(normalized):
            # Prefer whitespace in the final quarter, but preserve forward
            # progress even when configured overlap is almost the chunk size.
            lower = max(start + overlap + 1, end - size // 4)
            for position in range(end - 1, lower - 1, -1):
                if normalized[position].isspace():
                    end = position + 1
                    break
        content = normalized[start:end]
        if content.strip():
            if len(chunks) >= 4096:
                raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
            chunks.append(Chunk(content, sha256(content.encode("utf-8")).hexdigest(), len(content), (len(content) + 3) // 4))
        if end == len(normalized):
            break
        start = end - overlap
    return tuple(chunks)
