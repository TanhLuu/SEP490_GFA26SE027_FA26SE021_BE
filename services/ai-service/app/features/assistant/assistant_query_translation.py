"""One bounded search hint, never a fact, tool grant or answer."""
import json
from dataclasses import dataclass
from app.prompts.registry import PromptContract
from app.features.execution.schemas import Message
from app.features.execution.output_validation import SearchQueryValidator,evidence_numbers,strict_object
from app.core.errors import ExecutionError,ErrorCode

TRANSLATION_PROMPT=PromptContract('assistant.understanding','search-translation-v1',
    'Translate the supplied search question into English. Preserve the requested role, names and numbers. '
    'Do not answer it. Return only JSON with one query string, no added facts or extra questions.')
TRANSLATION_SCHEMA={'type':'object','properties':{'query':{'type':'string'}},'required':['query'],'additionalProperties':False}
def translation_messages(query):
    return (Message(role='system',content=TRANSLATION_PROMPT.instruction),
        Message(role='user',content=json.dumps({'search_question':query},ensure_ascii=False)))
@dataclass(frozen=True)
class TranslationValidator:
    source:str
    failure_code=ErrorCode.ASSISTANT_INVALID_RESPONSE
    def validate(self,value):
        try:
            data=json.loads(value,object_pairs_hook=strict_object)
            if not isinstance(data,dict) or set(data)!={'query'}:raise ValueError
            query=SearchQueryValidator(700).validate(data['query'])
            if '\n' in query or not evidence_numbers(query)<=evidence_numbers(self.source):raise ValueError
            return json.dumps({'query':query},ensure_ascii=False,separators=(',',':'))
        except (ValueError,TypeError):raise ExecutionError(self.failure_code) from None
