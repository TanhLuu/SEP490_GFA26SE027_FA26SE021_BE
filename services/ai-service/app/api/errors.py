import re

from fastapi import Request
from fastapi.responses import JSONResponse

from app.core.errors import ErrorCode


def safe_error(request: Request, code: str, status: int, *, max_question_chars=None):
    values = request.headers.getlist("X-Correlation-Id")
    correlation = values[0] if len(values) == 1 and re.fullmatch(r"[A-Za-z0-9._:-]{1,128}", values[0]) else None
    headers = {"X-Correlation-Id": correlation} if correlation else {}
    if request.url.path == "/internal/ai" or request.url.path.startswith("/internal/ai/"):
        headers["Cache-Control"] = "no-store"
    if status == 401:
        headers["WWW-Authenticate"] = "Bearer"
    # No pydantic input/errors(), raw exception, key path or token is serialized.
    return JSONResponse({"code":code, "message":"Request could not be completed.", "correlation_id":correlation, **({"max_question_chars":max_question_chars} if max_question_chars is not None else {})}, status_code=status, headers=headers)


def domain_status(code: ErrorCode):
    if code == ErrorCode.ENTITLEMENT_DENIED:
        return 403
    if code in {ErrorCode.ANALYSIS_LIMIT_REACHED, ErrorCode.RATE_LIMITED}:
        return 429
    if code in (ErrorCode.CONVERSATION_NOT_FOUND, ErrorCode.ENGAGEMENT_MODEL_NOT_FOUND):
        return 404
    if code in (ErrorCode.CONVERSATION_INACTIVE, ErrorCode.CONVERSATION_EXPIRED, ErrorCode.CONVERSATION_MESSAGE_LIMIT_REACHED,
                ErrorCode.ENGAGEMENT_MODEL_IN_USE):
        return 409
    if code.value.endswith("CONFLICT") or code == ErrorCode.ADVISORY_IN_PROGRESS:
        return 409
    if code in {ErrorCode.QUESTION_TOO_LONG, ErrorCode.ASSISTANT_VIETNAMESE_REQUIRED,
                ErrorCode.ASSISTANT_SENSITIVE_REQUEST}:
        return 422
    if code.value.endswith("TOO_LARGE"):
        return 413
    if code == ErrorCode.TIMEOUT:
        return 504
    if code in (ErrorCode.REJECTED, ErrorCode.OUTPUT_TRUNCATED) or code.value.endswith("INVALID_RESPONSE"):
        return 502
    if code == ErrorCode.CONTEXT_NOT_FOUND:
        return 404
    if code.value.endswith("INVALID_INPUT") or code == ErrorCode.EXPLANATION_SUBJECT_MISMATCH:
        return 400
    return 503
