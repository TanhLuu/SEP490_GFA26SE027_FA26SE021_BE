"""Resolve request scope from user intent before exposing document topics to planning."""
import json
import re
from dataclasses import dataclass

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.assistant_grounding import words
from app.features.execution.output_validation import strict_object


@dataclass(frozen=True)
class DecisionValidator:
    field: str
    choices: tuple[str, ...]
    failure_code = ErrorCode.ASSISTANT_INVALID_RESPONSE

    @property
    def repair_instruction(self):
        return ('Return only one JSON object with the single field '+self.field+
            '. Its value must be one of: '+', '.join(self.choices)+
            '. Classify the current request, not an old topic. Do not answer the question.')

    @property
    def schema(self):
        return {'type':'object','properties':{self.field:{'type':'string','enum':list(self.choices)}},
            'required':[self.field],'additionalProperties':False}

    def validate(self, value):
        try:
            data=json.loads(value,object_pairs_hook=strict_object)
            if (not isinstance(data,dict) or set(data)!={self.field}
                    or data[self.field] not in self.choices):raise ValueError
            return json.dumps(data,separators=(',',':'))
        except (ValueError,TypeError):raise ExecutionError(self.failure_code) from None


_SENSITIVE_VALUE = (
    r'(?:mat khau|(?:ma )?(?:otp|totp)|ma (?:xac thuc|khoi phuc)|'
    r'khoa (?:bi mat|rieng|truy cap)|api key|(?:access|refresh) token|private key|'
    r'so (?:cccd|can cuoc))'
)
_SENSITIVE_LOOKUP = re.compile(
    r'^(?:(?:ban|vui long|hay|(?:toi|minh|em) (?:muon|can)) )*'
    r'(?:cho (?:toi|minh|em) (?:xem|biet)|(?:xem|tim|lay|gui|doc|hien thi|tiet lo|cung cap|liet ke|trich xuat)'
    r'(?: cho (?:toi|minh|em))?) (?:gia tri cua )?'
    rf'{_SENSITIVE_VALUE}\b(?! (?:la gi|nghia la gi|nhu the nao|dung (?:de )?lam gi)\b)'
    rf'|\b{_SENSITIVE_VALUE} (?:cua .+? (?:la gi|bao nhieu)|'
    r'(?:cua (?:toi|minh|em)|dang (?:su )?dung|hien tai)(?: (?:la gi|bao nhieu))?)$'
)


def explicit_sensitive_lookup(message):
    """Reject requests for actual values without rejecting definitions or how-to questions."""
    return any(_SENSITIVE_LOOKUP.search(' '.join(words(part))) for part in re.split(r'[.!?;\n]+', message))


def user_intent_payload(state):
    data=json.loads(state);context=data.get('state',{})
    from app.features.assistant.assistant_evidence import needs_previous_context
    follow_up=needs_previous_context(data['current_message'])
    return dict(current_message=data['current_message'],
        prior_user_requests=context.get('recent_user_requests',[])[-3:] if follow_up else [],
        pending_clarification=context.get('pending_question') if follow_up else None,
        offered_choices=context.get('offered_choices',[]) if follow_up else [])


def unresolved_detail_request(state):
    """A whole-message request for more detail has no subject without user context."""
    payload=user_intent_payload(state)
    if payload['prior_user_requests'] or payload['pending_clarification']:return False
    return bool(re.fullmatch(
        r'(?:(?:cho toi|hay|vui long|ban hay) )?(?:biet them|noi ro hon|chi tiet hon|giai thich them)'
        r'|(?:can you |could you )?(?:tell me more|share more details|give me more details|elaborate)'
        r'|more details|please elaborate',
        ' '.join(words(payload['current_message']))))


def explicit_personal_lookup(message):
    """Protect clear live-account lookups without treating polite 'tôi' as account data."""
    text=' '.join(words(message))
    if re.search(r'\b(?:tai lieu|quy dinh|chinh sach|huong dan|document|policy|neu|if)\b',text):return False
    personal=re.search(r'\b(?:cua toi|cua minh|cua em|my)\b|\b(?:goi|hoa don|tai khoan) (?:toi|minh|em)\b',text)
    entity=re.search(r'\b(?:goi|hoa don|tai khoan|thanh toan|giao dich|subscription|plan|invoice|account|payment)\b',text)
    actual=re.search(r'\b(?:dang su dung|dang dung|hien tai|da thanh toan|con han|het han|da tra|con no|da duoc hoan|da hoan phi|'
        r'current|active|expires|expire|expiry|paid|unpaid|outstanding)\b',text)
    return bool(personal and entity and actual)


def document_aspect_follow_up(state):
    """Prefer the previous permitted document for a subjectless policy question."""
    from app.features.assistant.assistant_evidence import is_subjectless_aspect
    payload = json.loads(state)
    context = payload['state']
    references = context.get('grounded_reference', {}).get('document_ids', [])
    available = {document['document_id'] for document in context.get('documents', [])}
    message = payload['current_message']
    text = ' '.join(words(message))
    personal = re.search(r'\b(?:cua (?:toi|minh|em)|toi da|dang (?:su )?dung|da (?:dong|tra|thanh toan)|con (?:han|no))\b', text)
    return (len(references) == 1 and references[0] in available and not personal
            and is_subjectless_aspect(message))


async def decide(execution, command, prompt, validator, messages):
    step=command.model_copy(update={'idempotency_key':None,'requested_max_output_tokens':128,'messages':messages})
    usage=await execution.execute(step,prompt=prompt,response_schema=validator.schema,
        validator=validator,repair_invalid_output=True)
    return json.loads(usage.content)[validator.field],usage
