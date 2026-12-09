"""One optional lexical search hint for cross-language document comparisons."""
from dataclasses import dataclass
import json

from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.output_validation import SearchQueryValidator, evidence_numbers, strict_object
from app.features.execution.schemas import ExecutionRequest, Message
from app.prompts.registry import PromptContract

TRANSLATION_PROMPT = PromptContract('assistant.understanding', 'search-translation-v1',
    'Translate this search question into English, retaining names, requested roles and numbers. '
    'Return only JSON with one query string. Do not answer or add facts.')
TRANSLATION_SCHEMA = {'type': 'object', 'properties': {'query': {'type': 'string'}},
    'required': ['query'], 'additionalProperties': False}


@dataclass(frozen=True)
class TranslationValidator:
    source: str
    failure_code = ErrorCode.ASSISTANT_INVALID_RESPONSE

    def validate(self, value):
        try:
            data = json.loads(value, object_pairs_hook=strict_object)
            if not isinstance(data, dict) or set(data) != {'query'}:
                raise ValueError
            query = SearchQueryValidator(700).validate(data['query'])
            if '\n' in query or evidence_numbers(query) != evidence_numbers(self.source):
                raise ValueError
            return json.dumps({'query': query}, ensure_ascii=False)
        except (TypeError, ValueError):
            raise ExecutionError(self.failure_code) from None


async def english_search_hint(execution, command, query):
    request = ExecutionRequest(tenant_id=command.tenant_id, correlation_id=command.correlation_id,
        capability=TRANSLATION_PROMPT.key, requested_max_output_tokens=256, messages=(
            Message(role='system', content=TRANSLATION_PROMPT.instruction),
            Message(role='user', content=json.dumps({'search_question': query}, ensure_ascii=False)),
        ))
    try:
        result = await execution.execute(request, prompt=TRANSLATION_PROMPT, response_schema=TRANSLATION_SCHEMA,
            validator=TranslationValidator(query), repair_invalid_output=False)
    except ExecutionError as error:
        if error.code not in {ErrorCode.ASSISTANT_INVALID_RESPONSE, ErrorCode.OUTPUT_TRUNCATED,
                              ErrorCode.TIMEOUT, ErrorCode.UNAVAILABLE}:
            raise
        return None
    return json.loads(result.content)['query']
