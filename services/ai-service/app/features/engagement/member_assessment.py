"""Member care text. Insights chooses the points (what stands out, what to do about it); the model only puts each one
into natural Vietnamese, and a sentence that says anything else is replaced by the point itself."""
import json
import re
from dataclasses import dataclass

from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.output_validation import AssistantOutputValidator, strict_object, evidence_numbers

CODES = frozenset(('EVENTS_ATTENDED', 'COMMUNITY_PARTICIPATIONS', 'B2B_POSTS_PUBLISHED', 'B2B_CONNECTIONS_MADE'))
CLASSIFICATIONS = frozenset(('NEEDS_ATTENTION', 'NORMAL', 'INSUFFICIENT_DATA'))
MAX_POINTS = 3
# A sentence that reaches this length was cut off while rambling, so its point is shown instead.
MAX_SENTENCE = 320


def _texts(values, limit):
    return isinstance(values, list) and 0 < len(values) <= limit and all(
        isinstance(value, str) and 0 < len(value.strip()) <= 600 for value in values)


def care_points(facts):
    """The points in the shape of the answer. The model sees only these sentences, never the raw counts, so it has
    nothing to reinterpret."""
    care = facts["care"]
    return {"observations": care["insights"],
        "suggested_actions": [{"action": item["action"], "reason": item["situation"]} for item in care["focus"]]}


def response_schema(facts):
    """One rewritten sentence for each point, in the same order."""
    text = {'type': 'string', 'pattern': '^[A-ZÀ-Ỹ][^\\n"]{10,%d}$' % (MAX_SENTENCE - 1)}
    reason = {'type': 'string', 'pattern': '^[a-zà-ỹ0-9][^\\n"]{10,%d}$' % (MAX_SENTENCE - 1)}

    def items(count, item):
        return {'type': 'array', 'minItems': count, 'maxItems': count, 'items': item}

    def record(**properties):
        return {'type': 'object', 'additionalProperties': False, 'required': list(properties), 'properties': properties}
    care = facts["care"]
    return record(observations=items(len(care["insights"]), text),
        suggested_actions=items(len(care["focus"]), record(action=text, reason=reason)))


def assessment_facts(summary):
    try:
        value = json.loads(summary, object_pairs_hook=strict_object)
        activities = value['activities']
        if len(activities) != 4 or {a['code'] for a in activities} != CODES:
            raise ValueError('Unexpected activities')
        for item in activities:
            if not isinstance(item['available'], bool) or isinstance(item['count'], bool) or not isinstance(item['count'], (int, float)) or not 0 <= item['count'] <= 1_000_000:
                raise ValueError('Invalid measurement')
        if not isinstance(value['financial_read'], bool):
            raise ValueError('Invalid financial scope')
        if not value['financial_read'] and (value.get('overdue_invoices') is not None or value.get('oldest_due_at') is not None):
            raise ValueError('Unexpected financial facts')
        classification = value.get('model_classification')
        if classification is not None and (not isinstance(classification, dict)
                or set(classification) != {'result', 'reasons', 'evaluated_at'}
                or classification['result'] not in CLASSIFICATIONS or not isinstance(classification['reasons'], list)
                or len(classification['reasons']) > 3
                or any(not isinstance(r, str) or not 0 < len(r) <= 300 for r in classification['reasons'])):
            raise ValueError('Invalid model classification')
        care = value.get('care')
        if (not isinstance(care, dict) or not _texts(care.get('insights'), MAX_POINTS) or not isinstance(care.get('focus'), list)
                or not 0 < len(care['focus']) <= MAX_POINTS or any(not isinstance(item, dict)
                    or not _texts([item.get('situation'), item.get('action')], 2)
                    or item.get('occasion') is not None and not _texts([item['occasion']], 1) for item in care['focus'])):
            raise ValueError('Invalid care points')
        return value
    except (ValueError, TypeError, KeyError):
        raise ExecutionError(ErrorCode.ENGAGEMENT_INVALID_INPUT) from None


# Words that turn a point into another claim when the sentence has them and the point does not (or the reverse).
_NEGATION = re.compile(r"\b(?:không|chưa|chẳng|thiếu)\b")
_CHANGES = tuple(re.compile(pattern) for pattern in (
    r"\b(?:tăng|tích cực hơn|nhiều hơn|cải thiện|tốt lên)\b", r"\b(?:giảm|ít hơn|chậm lại|sụt|kém)\b", r"\b(?:dừng|ngừng|ngưng)\b"))
# A figure in words, or a kind of activity, that the point does not mention is a new claim too.
_NAMED = re.compile(r"\b(?:hai|ba|bốn|năm|sáu|bảy|tám|chín|mười|sự kiện|khảo sát|biểu quyết|giao thương|kết nối|hóa đơn|gia hạn)\b")
# "tích cực hơn tháng trước" must not become "tháng trước tích cực hơn", which says the opposite.
_THAN_LAST_MONTH = re.compile(r"(?:hơn(?: so với)?|so với) tháng trước")
# Share of syllables the point does not contain. Linking words and politeness fit within it; a new claim does not.
_MAX_NEW_WORDS = 0.25


def _words(text):
    return re.findall(r"[^\W\d_]+", text.casefold())


def _says_only(statement, point, *, exact=False):
    """Whether the sentence is the point in other words: no new figure, direction of change, negation or subject."""
    said, given = statement.casefold(), point.casefold()
    if "%" in statement or not evidence_numbers(statement) <= evidence_numbers(point):
        return False
    if not set(_NAMED.findall(said)) <= set(_NAMED.findall(given)):
        return False
    if any(change.search(said) and not change.search(given) for change in _CHANGES):
        return False
    if _THAN_LAST_MONTH.search(given) and not _THAN_LAST_MONTH.search(said):
        return False
    if exact and (bool(_NEGATION.search(said)) != bool(_NEGATION.search(given))
            or any(bool(change.search(said)) != bool(change.search(given)) for change in _CHANGES)):
        return False
    words, known = _words(statement), set(_words(point))
    return bool(words) and sum(word not in known for word in words) / len(words) <= _MAX_NEW_WORDS


def _sentence(text):
    text = text.strip().rstrip(" .;,")
    return text[:1].upper() + text[1:] + "."


@dataclass(frozen=True)
class MemberAssessmentOutputValidator:
    facts: dict
    max_chars: int
    failure_code: ErrorCode = ErrorCode.ENGAGEMENT_INVALID_RESPONSE

    def validate(self, content):
        try:
            if len(content) > min(16384, self.max_chars * 4 + 1024):
                raise ValueError("Too large")
            value = json.loads(content, object_pairs_hook=strict_object)
            care = self.facts["care"]
            if not isinstance(value, dict) or set(value) != {"observations", "suggested_actions"}:
                raise ValueError("Invalid support summary shape")
            observations, suggestions = value["observations"], value["suggested_actions"]
            if (not isinstance(observations, list) or len(observations) != len(care["insights"])
                    or not all(isinstance(text, str) for text in observations)
                    or not isinstance(suggestions, list) or len(suggestions) != len(care["focus"])
                    or not all(isinstance(item, dict) and set(item) == {"action", "reason"}
                        and all(isinstance(text, str) for text in item.values()) for item in suggestions)):
                raise ValueError("Invalid prose list")
            return json.dumps({
                "observations": [self.observation(text, point) for text, point in zip(observations, care["insights"])],
                "suggested_actions": [self.suggestion(text, point) for text, point in zip(suggestions, care["focus"])],
            }, sort_keys=True, separators=(",", ":"), ensure_ascii=False)
        except (ValueError, TypeError, KeyError, RecursionError):
            raise ExecutionError(self.failure_code) from None

    def prose(self, text):
        if len(text) >= MAX_SENTENCE:
            return ""
        try:
            return AssistantOutputValidator(min(self.max_chars, 1200), self.failure_code).validate(text).strip(" .;,")
        except ExecutionError:
            return ""

    def observation(self, text, point):
        return _sentence(self.rewritten(text, point, exact=True))

    def suggestion(self, written, item):
        """What to do, then this member's own reason. Each half is checked against its own source."""
        action = self.rewritten(written["action"], item["action"], keep=item.get("occasion") or "")
        reason = self.rewritten(re.sub(r"^(?:bởi\s+)?vì\s+", "", written["reason"], flags=re.IGNORECASE), item["situation"], exact=True)
        return _sentence(f"{action}, vì {reason[:1].lower() + reason[1:]}")

    def rewritten(self, text, point, *, exact=False, keep=""):
        """The model's sentence, or the point itself when the sentence drops a figure or the activity it names, or adds a claim."""
        prose, name = self.prose(text), self.facts.get("company_name") or ""
        if keep:
            prose = re.sub(rf"[\"'‘’“”]*{re.escape(keep)}[\"'‘’“”]*", lambda _: f"“{keep}”", prose, flags=re.IGNORECASE)
        faithful = (prose and evidence_numbers(point) <= evidence_numbers(prose) and keep.casefold() in prose.casefold()
            and _says_only(prose, f"{point} {name} ban quản trị nên hãy", exact=exact))
        return prose if faithful else point
