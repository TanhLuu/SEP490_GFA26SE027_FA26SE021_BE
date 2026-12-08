"""Untrusted model content is validated in memory before execution success."""
import json
import logging
import re
from dataclasses import dataclass
from typing import Protocol


from app.core.errors import ErrorCode, ExecutionError


def reject_output(code, reason):
    # Fixed application-owned reasons only. Never log raw model/user/source text.
    logging.getLogger(__name__).warning('model_output_rejected code=%s reason=%s', code.value, reason)
    raise ExecutionError(code)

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
            reject_output(self.failure_code, 'PLAIN_TEXT_CONTRACT')
        # Plain text remains untrusted; this is not frontend HTML sanitization.
        return value


def strict_object(pairs):
    value = {}
    for key, item in pairs:
        if key in value:
            raise ValueError("Duplicate JSON member")
        value[key] = item
    return value


VIETNAMESE_MARKS = frozenset("ăâđêôơưàáảãạằắẳẵặầấẩẫậèéẻẽẹềếểễệìíỉĩịòóỏõọồốổỗộờớởỡợùúủũụừứửữựỳýỷỹỵ")


def looks_vietnamese(text: str) -> bool:
    """Vietnamese prose marks a large share of its words; English with a few Vietnamese names does not."""
    words = re.findall(r"[^\W\d_]+", text.casefold())
    marked = sum(1 for word in words if any(character in VIETNAMESE_MARKS for character in word))
    return marked >= 2 and marked * 3 >= len(words)


@dataclass(frozen=True)
class AssistantOutputValidator:
    max_chars: int
    failure_code: ErrorCode = ErrorCode.ASSISTANT_INVALID_RESPONSE
    allow_english: bool = False

    def validate(self, content: str) -> str:
        value = SearchQueryValidator(self.max_chars, self.failure_code).validate(content)
        words = re.findall(r"[^\W\d_]+", value.casefold())
        if not self.allow_english and words and not (looks_vietnamese(value) or
                len(words) <= 4 and any(char in VIETNAMESE_MARKS for char in value.casefold())):
            reject_output(self.failure_code, 'VIETNAMESE_PROSE')
        return value


@dataclass(frozen=True)
class SearchQueryValidator:
    """A planner search query is never shown to the user, so it may be typed without accents ("so duong day nong")
    or be a borrowed word ("hotline"); it must still be plain text without other scripts or prompt markers."""
    max_chars: int
    failure_code: ErrorCode = ErrorCode.ASSISTANT_INVALID_RESPONSE

    def validate(self, content: str) -> str:
        value = PlainTextOutputValidator(self.max_chars, self.failure_code).validate(content)
        # A few Chinese words inside otherwise Vietnamese prose bypass a language-ratio check.
        # Prompt boundaries must never become user-facing answer text either.
        if re.search(r"[\u0400-\u052f\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af\uf900-\ufaff\U00020000-\U000323af]", value) or re.search(
                r"\[\s*(?:END\s+)?(?:USER\s+DATA|CONTEXT(?:\s+\d+)?|SYSTEM(?:\s+DATA)?|ASSISTANT(?:\s+DATA)?)\s*\]|<\|[^\n]*?\|>",
                value, re.IGNORECASE):
            reject_output(self.failure_code, 'LANGUAGE_OR_INTERNAL_MARKER')
        return value


def _numbers(text: str) -> set[str]:
    """Numbers in model output as bare digit strings ("3.000.000" and "3000000" are the same)."""
    return {re.sub(r"\D", "", token) for token in re.findall(r"\d[\d.,]*\d|\d", text)}


def _evidence_numbers(text: str) -> set[str]:
    """Numbers the data supports: as written, without a 1-2 digit decimal part ("325000.00" is quoted
    "325.000"), and a long decimal such as a score 0.80123 rounded to 1-3 places."""
    found = set()
    for token in re.findall(r"\d[\d.,]*\d|\d", text):
        found.add(re.sub(r"\D", "", token))
        found.add(re.sub(r"\D", "", re.sub(r"[.,]\d{1,2}$", "", token)))
        if re.fullmatch(r"\d+\.\d{3,}", token):
            found.update(re.sub(r"\D", "", f"{float(token):.{places}f}") for places in (1, 2, 3))
    return found


@dataclass(frozen=True)
class RecommendationExplanationOutputValidator:
    max_chars: int
    failure_code: ErrorCode = ErrorCode.EXPLANATION_INVALID_RESPONSE
    # Text the explanation may draw on; a number of two or more digits that it does not contain is invented.
    evidence: str = ""
    repair_instruction: str = ("Gọi bài của người hỏi là \"bài của doanh nghiệp bạn\" và gọi bên kia bằng tên doanh nghiệp; "
        "không viết SUBJECT, CANDIDATE hay chữ trong ngoặc vuông. Chỉ dùng con số có trong dữ liệu.")

    def validate(self, content: str) -> str:
        value = PlainTextOutputValidator(self.max_chars, self.failure_code).validate(content)
        if not looks_vietnamese(value):
            raise ExecutionError(self.failure_code)
        # Bracketed text is a block label unless the data itself contains it (a name such as "[DEMO G2] …").
        quoted = {item.casefold() for item in re.findall(r"\[[^\]\n]{1,40}\]", self.evidence)}
        if re.search(r"\b(?:SUBJECT|CANDIDATE)\b", value, re.IGNORECASE) or any(
                item.casefold() not in quoted for item in re.findall(r"\[[^\]\n]{1,40}\]", value)):
            reject_output(self.failure_code, 'INTERNAL_LABEL')
        if self.evidence:
            known = _evidence_numbers(self.evidence)
            if any(len(number) >= 2 and number not in known for number in _numbers(value)):
                reject_output(self.failure_code, 'UNGROUNDED_NUMBER')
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


def evidence_numbers(text):
    from decimal import Decimal
    from app.features.knowledge.temporal_evidence import canonical_date
    result = set()
    for raw in re.findall(r"\d+(?:[.,:/-]\d+)*", text):
        if re.fullmatch(r"\d{1,3}(?:[.,]\d{3})+", raw):
            result.add(raw.replace(".", "").replace(",", ""))
        elif any(char in raw for char in "/:-"):
            result.add(canonical_date(raw) or re.sub(r"\d+", lambda match: str(int(match.group())), raw))
            result.update(str(int(value)) for value in re.findall(r"\d+", raw))
        else:
            result.add(str(int(raw)) if raw.isdigit() else
                format(Decimal(raw.replace(",", ".")).normalize(), 'f')
                if re.fullmatch(r'\d+[.,]\d+', raw) else raw.replace(',', '.'))
    return result


@dataclass(frozen=True)
class EvidenceBoundOutputValidator:
    inner: OutputValidator
    citation_count: int
    evidence: str
    complete_dates: bool = False
    # The user's own message: echoing its figures ("50 tuổi", "ngày 25/02/2027") is not an invented fact.
    user_text: str = ''

    @property
    def failure_code(self):
        return self.inner.failure_code

    def validate(self, content):
        value = GroundedOutputValidator(self.inner, self.citation_count).validate(content)
        supplied = self.evidence + ('\n' + self.user_text if self.user_text else '')
        # Machine identifiers must match as whole tokens. Checking their
        # component numbers separately permits mixing a document code with a
        # number from a different identifier in the same evidence.
        identifiers=lambda text:{token.casefold() for token in re.findall(r'\b[A-Za-z0-9]+(?:_[A-Za-z0-9]+)+\b',text)
                                 if any(char.isdigit() for char in token)}
        if not identifiers(value)<=identifiers(supplied):
            reject_output(self.failure_code,'IDENTIFIER_NOT_IN_EVIDENCE')
        # Accept only valid historical source markers, then omit them from user-facing prose.
        value = re.sub(r"\s*\[\d+\]", "", value).strip()
        if self.complete_dates:
            from app.features.knowledge.temporal_evidence import expand_short_dates
            value = expand_short_dates(value, self.evidence)
        prose = re.sub(r"(?m)^\s*\d+[.)]\s+", "", value)
        if not evidence_numbers(prose).issubset(evidence_numbers(supplied)):
            reject_output(self.failure_code, 'NUMBER_NOT_IN_EVIDENCE')
        from app.features.knowledge.temporal_evidence import supported_temporals
        if not supported_temporals(prose, supplied):
            reject_output(self.failure_code, 'TEMPORAL_BINDING')
        if self.complete_dates:
            from app.features.knowledge.temporal_evidence import complete_calendar_sentences
            value = self.inner.validate(complete_calendar_sentences(value, self.evidence))
        return value
