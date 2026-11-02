from pydantic import ValidationError

from app.core.config import Settings
from app.features.matching.schemas import MatchRequest, PreparedMatch
from app.features.knowledge.context_chunker import normalize_content
from app.core.errors import ErrorCode, ExecutionError


def normalize_match_text(value: str, settings: Settings, *, profile: bool = False) -> str:
    # Reuse Phase 3 normalization/obvious-secret rejection; no duplicate DLP
    # implementation and no changes to context/RAG semantics.
    limit = settings.match_max_profile_chars if profile else settings.match_max_query_chars
    try:
        return normalize_content(value, settings.model_copy(update={"context_max_document_chars": limit}))
    except ExecutionError as failure:
        code = ErrorCode.MATCH_CANDIDATE_TOO_LARGE if profile and failure.code == ErrorCode.CONTEXT_DOCUMENT_TOO_LARGE else ErrorCode.MATCH_INVALID_INPUT
        raise ExecutionError(code) from None


def prepare_match(request: MatchRequest, settings: Settings) -> PreparedMatch:
    try:
        validated = MatchRequest.model_validate(request.model_dump())
    except ValidationError:
        raise ExecutionError(ErrorCode.MATCH_INVALID_INPUT) from None
    query = normalize_match_text(validated.query_text, settings)
    top_k = validated.top_k if validated.top_k is not None else settings.match_default_top_k
    if top_k > settings.match_max_top_k:
        raise ExecutionError(ErrorCode.MATCH_INVALID_INPUT)
    return PreparedMatch(validated, query, top_k)
