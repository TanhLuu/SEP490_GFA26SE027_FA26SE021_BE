"""Evidence-grounded member support summaries. The model writes no scores or risk judgments of its own; it may use the
trained classifier's result (model_classification) supplied by Insights to state its reasons.

Only the observations are kept. What to do about them is decided by Insights' rules over real events, surveys, votes and
business needs. The prompt still names suggested_actions because the deployed model was fine-tuned on that exact text; the
response schema leaves the key out, and an answer that has it anyway (a provider without schemas) loses it in `service`."""
import json
import re
from dataclasses import dataclass
from datetime import datetime, timedelta, timezone

from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.output_validation import AssistantOutputValidator, strict_object, evidence_numbers

CODES = frozenset(('EVENTS_ATTENDED', 'COMMUNITY_PARTICIPATIONS', 'B2B_POSTS_PUBLISHED', 'B2B_CONNECTIONS_MADE'))
CLASSIFICATIONS = frozenset(('NEEDS_ATTENTION', 'NORMAL', 'INSUFFICIENT_DATA'))
_TEXT = {'type': 'string', 'minLength': 12, 'maxLength': 600, 'pattern': '^[A-Za-zÀ-ỹ].*$'}
RESPONSE_SCHEMA = {'type': 'object', 'additionalProperties': False, 'required': ['observations'],
    'properties': {'observations': {'type': 'array', 'minItems': 1, 'maxItems': 6, 'items': _TEXT}}}

# What an observation is about. A sentence naming several activities is left alone: its numbers cannot be attributed.
_TOPICS = {'EVENTS_ATTENDED': r'sự kiện', 'COMMUNITY_PARTICIPATIONS': r'khảo sát|bình chọn|biểu quyết|bỏ phiếu',
           'B2B_POSTS_PUBLISHED': r'bài (?:đăng|giao thương|viết|mua|bán|b2b)', 'B2B_CONNECTIONS_MADE': r'kết nối|đối tác mới'}
_NONE = r'\b(?:chưa|không)\b(?:\s+\w+){0,3}?\s+(?:tham dự|tham gia|ghi nhận|có|đăng|phát sinh|trả lời|bỏ phiếu)\b|\b(?:chưa|không) (?:tham dự|tham gia|ghi nhận|có|đăng|phát sinh|trả lời|bỏ phiếu)\b'
_TAKEN = {'EVENTS_ATTENDED': r'(?:tham dự|tham gia)(?: được)? (\d+)', 'COMMUNITY_PARTICIPATIONS': r'(?:tham gia|trả lời|bỏ phiếu)(?: được)? (\d+)',
          'B2B_POSTS_PUBLISHED': r'(\d+) bài', 'B2B_CONNECTIONS_MADE': r'(\d+) (?:đối tác|kết nối)'}


def contradicts(statement: str, facts: dict) -> bool:
    """True when the sentence says something the facts deny: a wrong count, "chưa tham gia" for a member who did (or could
    not), the wrong renewal state, term end or classifier group. Numbers absent from the facts are refused separately."""
    text = statement.casefold()
    result = (facts.get('model_classification') or {}).get('result')
    group = re.search(r'nhóm (bình thường|cần quan tâm)', text)
    if group:
        return result != ('NORMAL' if group.group(1) == 'bình thường' else 'NEEDS_ATTENTION')
    if re.search(r'\bđã\b[^,.;]{0,30}\bgia hạn', text) and not facts.get('already_renewed'):
        return True
    if re.search(r'\bchưa\b[^,.;]{0,20}\bgia hạn', text) and facts.get('already_renewed'):
        return True
    ended = re.search(r'kết thúc[^.;]{0,40}?(\d{1,2})/(\d{1,2})/(\d{4})', text)
    if ended and 'kỳ' in text:
        try:
            ends = datetime.fromisoformat(str(facts.get('membership_ends_at')).replace('Z', '+00:00'))
        except ValueError:
            return True
        day = tuple(int(value) for value in ended.groups())
        # The same instant may be written as its UTC or its Vietnamese date.
        return day not in {(d.day, d.month, d.year) for d in (ends, ends.astimezone(timezone(timedelta(hours=7))))}
    topics = [code for code, pattern in _TOPICS.items() if re.search(pattern, text)]
    if len(topics) != 1:
        return False
    fact = next(a for a in facts['activities'] if a['code'] == topics[0])
    if re.search(_NONE, text) and (fact['count'] > 0 or not fact['available'] and not re.search(r'áp dụng|dữ liệu', text)):
        return True
    allowed = {int(fact['count'])}
    if topics[0] == 'B2B_POSTS_PUBLISHED' and facts.get('active_sell_posts') is not None:
        allowed.add(int(facts['active_sell_posts']))  # "đang có 2 bài bán" counts open posts, not this period's.
    return any(int(value) not in allowed for value in re.findall(_TAKEN[topics[0]], text))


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
        return value
    except (ValueError, TypeError, KeyError):
        raise ExecutionError(ErrorCode.ENGAGEMENT_INVALID_INPUT) from None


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
            if not isinstance(value, dict) or not {"observations"} <= set(value) <= {"observations", "suggested_actions"}:
                raise ValueError("Invalid support summary shape")
            evidence = evidence_numbers(json.dumps(self.facts, ensure_ascii=False))
            for key, limit in (("observations", 6), ("suggested_actions", 3)):
                if key not in value:
                    continue
                if not isinstance(value[key], list) or not 1 <= len(value[key]) <= limit:
                    raise ValueError("Invalid prose list")
                items=[]
                for statement in value[key]:
                    if not isinstance(statement,str):raise ValueError("Invalid prose")
                    statement=AssistantOutputValidator(min(self.max_chars,1200),self.failure_code).validate(statement)
                    if not evidence_numbers(statement).issubset(evidence) or re.search(r"\d\s*%",statement):
                        raise ValueError("Unsupported numeric statement")
                    items.append(statement)
                value[key]=items
            # One wrong sentence does not cost the administrator the others; an answer with nothing true left is refused.
            value["observations"] = [x for x in value["observations"] if not contradicts(x, self.facts)]
            if not value["observations"]:
                raise ValueError("Every observation contradicts the facts")
            return json.dumps(value,sort_keys=True,separators=(",",":"),ensure_ascii=False)
        except (ValueError,TypeError,KeyError,RecursionError):
            raise ExecutionError(self.failure_code) from None
