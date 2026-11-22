"""Small shared helpers, not another execution/retrieval framework."""
import asyncio
import hashlib
import json
from time import monotonic

from pydantic import ValidationError
from sqlalchemy import select
from sqlalchemy.exc import SQLAlchemyError

from app.models import AiExecution
from app.features.knowledge.context_chunker import normalize_content
from app.core.errors import ErrorCode, ExecutionError


def sha(value: str) -> str:
    return hashlib.sha256(value.encode("utf-8")).hexdigest()


def validate_request(request, schema, code):
    try:
        return schema.model_validate(request.model_dump())
    except (ValidationError, AttributeError):
        raise ExecutionError(code) from None


def normalized_text(value, limit, settings, code):
    try:
        return normalize_content(value, settings.model_copy(update={"context_max_document_chars": limit}))
    except ExecutionError:
        raise ExecutionError(code) from None


def data_block(label: str, value) -> str:
    content = json.dumps(value, ensure_ascii=False, separators=(",", ":"))
    for char, escaped in (("[", "\\u005b"), ("]", "\\u005d"), ("<", "\\u003c"), (">", "\\u003e"), ("&", "\\u0026")):
        content = content.replace(char, escaped)
    return f"[{label} DATA]\n{content}\n[END {label} DATA]"


def scoped_execution_key(scope, key):
    # Keep DB key length bounded and isolate source-specific capability scopes.
    return None if key is None else sha(json.dumps([scope, key], separators=(",", ":")))


async def find_result(database, model, filters, fingerprint, conflict, *, tenant_id, execution_id=None, timeout=0, caller_fingerprint=None):
    if database.sessions is None:
        raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE)
    deadline = monotonic() + timeout
    try:
        while True:
            # Each poll uses a short fresh READ COMMITTED transaction. Never
            # hold a connection/lock across provider IO or a wait interval.
            async with database.sessions() as session:
                row = await session.scalar(select(model).where(*filters))
                if row is not None:
                    stored_caller = getattr(row, "request_fingerprint", None)
                    matches = stored_caller == caller_fingerprint if caller_fingerprint is not None and stored_caller is not None else row.input_fingerprint == fingerprint
                    if not matches:
                        raise ExecutionError(conflict)
                    return row
                if execution_id is not None:
                    execution = await session.scalar(select(AiExecution).where(
                        AiExecution.id == execution_id, AiExecution.tenant_id == tenant_id))
                    if execution is None:
                        raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE)
                    if execution.status in {"FAILED", "CANCELLED"}:
                        raise ExecutionError(ErrorCode(execution.error_code), execution_id)
            if monotonic() >= deadline:
                if execution_id is not None:
                    # A crashed/stale RUNNING claim is never automatically sent
                    # again. Caller may poll; recovery policy belongs to Phase 7.
                    raise ExecutionError(ErrorCode.ADVISORY_IN_PROGRESS, execution_id)
                return None
            await asyncio.sleep(.02)
    except SQLAlchemyError:
        raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE) from None
