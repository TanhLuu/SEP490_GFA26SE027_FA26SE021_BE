"""Untrusted model content is validated in memory before execution success."""
import json
import re
from dataclasses import dataclass
from typing import Protocol

from app.services.errors import ErrorCode, ExecutionError


class OutputValidator(Protocol):
    failure_code: ErrorCode

    def validate(self, content: str) -> str: ...


@dataclass(frozen=True)
class PlainTextOutputValidator:
    max_chars: int
    failure_code: ErrorCode

    def validate(self, content: str) -> str:
        value = content.replace("\r\n", "\n").replace("\r", "\n").strip()
        if not value or len(value) > self.max_chars or "\x00" in value or re.search(r"<\s*/?\s*[A-Za-z!][^>]*>", value):
            raise ExecutionError(self.failure_code)
        # Plain text remains untrusted; this is not frontend HTML sanitization.
        return value


def strict_object(pairs):
    value = {}
    for key, item in pairs:
        if key in value:
            raise ValueError("Duplicate JSON member")
        value[key] = item
    return value


@dataclass(frozen=True)
class EngagementAnalysisOutputValidator:
    max_chars: int
    failure_code: ErrorCode = ErrorCode.ENGAGEMENT_INVALID_RESPONSE

    def validate(self, content: str) -> str:
        try:
            # Bound parsing independently of transport's byte ceiling.
            if len(content) > 6 * self.max_chars + 256:
                raise ValueError("Structured output too large")
            value = json.loads(content, object_pairs_hook=strict_object)
            if not isinstance(value, dict) or set(value) != {"engagement_level", "rationale"}:
                raise ValueError("Unexpected shape")
            if not isinstance(value["engagement_level"], str) or value["engagement_level"] not in {"LOW", "MEDIUM", "HIGH", "UNKNOWN"}:
                raise ValueError("Unsupported label")
            if not isinstance(value["rationale"], str):
                raise ValueError("Invalid rationale")
            value["rationale"] = PlainTextOutputValidator(self.max_chars, self.failure_code).validate(value["rationale"])
            return json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False)
        except (ValueError, TypeError, RecursionError):
            raise ExecutionError(self.failure_code) from None
