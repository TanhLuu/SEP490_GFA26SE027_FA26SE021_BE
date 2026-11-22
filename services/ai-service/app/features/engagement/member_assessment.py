"""Evidence-grounded member support summaries. The model writes no scores or risk judgments of its own; it may use the
trained classifier's result (model_classification) supplied by Insights to aim its suggestions."""
import json
import re
from dataclasses import dataclass

from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.output_validation import AssistantOutputValidator, strict_object, evidence_numbers

CODES = frozenset(('EVENTS_ATTENDED', 'COMMUNITY_PARTICIPATIONS', 'B2B_POSTS_PUBLISHED', 'B2B_CONNECTIONS_MADE'))
CLASSIFICATIONS = frozenset(('NEEDS_ATTENTION', 'NORMAL', 'INSUFFICIENT_DATA'))
_TEXT = {'type': 'string', 'minLength': 12, 'maxLength': 600, 'pattern': '^[A-Za-zÀ-ỹ].*$'}
RESPONSE_SCHEMA = {'type': 'object', 'additionalProperties': False,
    'required': ['observations', 'suggested_actions'],
    'properties': {'observations': {'type': 'array', 'minItems': 1, 'maxItems': 6, 'items': _TEXT},
        'suggested_actions': {'type': 'array', 'minItems': 1, 'maxItems': 3, 'items': _TEXT}}}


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
            if not isinstance(value, dict) or set(value) != {"observations", "suggested_actions"}:
                raise ValueError("Invalid support summary shape")
            evidence = evidence_numbers(json.dumps(self.facts, ensure_ascii=False))
            for key, limit in (("observations", 6), ("suggested_actions", 3)):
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
            return json.dumps(value,sort_keys=True,separators=(",",":"),ensure_ascii=False)
        except (ValueError,TypeError,KeyError,RecursionError):
            raise ExecutionError(self.failure_code) from None
