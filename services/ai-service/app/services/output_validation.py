"""Untrusted model content is validated in memory before execution success."""
import json
import re
from dataclasses import dataclass
from typing import Protocol

from pydantic import ValidationError

from app.schemas.event_planning import EventPlanProposal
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
class EventPlanOutputValidator:
    failure_code: ErrorCode = ErrorCode.EVENT_PLANNING_INVALID_RESPONSE

    def validate(self, content: str) -> str:
        try:
            if len(content.encode("utf-8")) > 24000:
                raise ValueError("Structured output too large")
            value = json.loads(content, object_pairs_hook=strict_object)
            proposal = EventPlanProposal.model_validate(value, strict=True)

            def validate_text(item):
                if isinstance(item, str):
                    PlainTextOutputValidator(1000, self.failure_code).validate(item)
                    if re.search(r"\b(?:PUBLISHED|APPROVED)\b", item):
                        raise ValueError("Authoritative status is not proposal content")
                elif isinstance(item, list):
                    for nested in item:
                        validate_text(nested)
                elif isinstance(item, dict):
                    for nested in item.values():
                        validate_text(nested)

            validate_text(proposal.model_dump())
            return proposal.model_dump_json()
        except (ValidationError, ValueError, TypeError, RecursionError):
            raise ExecutionError(self.failure_code) from None


VIETNAMESE_MARKS = frozenset("ăâđêôơưàáảãạằắẳẵặầấẩẫậèéẻẽẹềếểễệìíỉĩịòóỏõọồốổỗộờớởỡợùúủũụừứửữựỳýỷỹỵ")


def looks_vietnamese(text: str) -> bool:
    """Vietnamese prose marks a large share of its words; English with a few Vietnamese names does not."""
    words = re.findall(r"[^\W\d_]+", text.casefold())
    marked = sum(1 for word in words if any(character in VIETNAMESE_MARKS for character in word))
    return marked >= 2 and marked * 5 >= len(words)


@dataclass(frozen=True)
class RecommendationExplanationOutputValidator:
    max_chars: int
    failure_code: ErrorCode = ErrorCode.EXPLANATION_INVALID_RESPONSE

    def validate(self, content: str) -> str:
        value = PlainTextOutputValidator(self.max_chars, self.failure_code).validate(content)
        if not looks_vietnamese(value):
            raise ExecutionError(self.failure_code)
        return value


@dataclass(frozen=True)
class EngagementAnalysisOutputValidator:
    max_chars: int
    failure_code: ErrorCode = ErrorCode.ENGAGEMENT_INVALID_RESPONSE
    # Rationales are shown to Vietnamese administrators; an answer in another language is rejected.
    vietnamese: bool = False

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
            if self.vietnamese and not looks_vietnamese(value["rationale"]):
                raise ValueError("Rationale is not Vietnamese")
            return json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False)
        except (ValueError, TypeError, RecursionError):
            raise ExecutionError(self.failure_code) from None


@dataclass(frozen=True)
class GroundedOutputValidator:
    inner: OutputValidator
    citation_count: int

    @property
    def failure_code(self):
        return self.inner.failure_code

    def validate(self, content):
        value = self.inner.validate(content)
        if any(not 1 <= int(marker) <= self.citation_count for marker in re.findall(r"\[(\d+)\]", value)):
            raise ExecutionError(self.failure_code)
        return value
