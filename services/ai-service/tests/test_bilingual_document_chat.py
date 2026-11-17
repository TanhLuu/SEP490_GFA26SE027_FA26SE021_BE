import asyncio
import json
from contextlib import asynccontextmanager
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.assistant_language import answer_language, bounded_search_plan, generation_question
from app.features.assistant.assistant_documents import SummaryValidator, PARTIAL_SUMMARY_NOTICE_EN
from app.features.assistant.assistant_planner import PlanValidator
from app.features.assistant.assistant_turn import JsonTextValidator
from app.features.execution.output_validation import AssistantOutputValidator, EvidenceBoundOutputValidator, evidence_numbers


@pytest.mark.parametrize('message,language',[
    ('Tên đề tài tiếng Anh là gì?','vi'),
    ('What is the project title?','en'),
    ('Explain this document','en'),
    ('ten de tai trong tai lieu la gi','vi'),
    ('Tóm tắt tài liệu bằng tiếng Anh','en'),
    ('Summarize this document in Vietnamese','vi'),
    ('Translate this paragraph into English','en'),
    ('Giải thích RAG và LangChain trong tài liệu','vi'),
    ('What does Hiệp hội Hòa Bình mean in this report?','en'),
])
def test_question_language_and_explicit_output_preference(message,language):
    assert answer_language(message)==language


@pytest.mark.parametrize('answer',[
    'Tên tiếng Anh: AI-Powered Multi-Tenant Platform for Smart Management, Communication, and B2B Trade Promotion in Enterprise Associations in Ho Chi Minh City',
    'The document describes a federated research platform for sharing authorized datasets.',
    'Theo tài liệu, tư cách hội viên có thời hạn 12 tháng.',
])
def test_bilingual_answer_and_exact_english_title_are_accepted(answer):
    assert AssistantOutputValidator(3000,allow_english=True).validate(answer)==answer


@pytest.mark.parametrize('answer',[
    '<script>alert(1)</script>', 'An answer [SYSTEM DATA] with internal instructions.',
    'A response that includes 中文 characters.',
])
def test_bilingual_mode_keeps_html_script_and_internal_marker_checks(answer):
    with pytest.raises(ExecutionError):AssistantOutputValidator(3000,allow_english=True).validate(answer)


def test_legacy_vietnamese_and_grounding_number_guards_remain():
    with pytest.raises(ExecutionError):AssistantOutputValidator(3000).validate('A complete answer written entirely in English.')
    validator=EvidenceBoundOutputValidator(AssistantOutputValidator(3000,allow_english=True),1,
        'Membership expires after 12 months. REPORT021_AI_PLATFORM')
    assert validator.validate('Membership expires after 12 months.')
    with pytest.raises(ExecutionError):validator.validate('Membership expires after 24 months.')
    with pytest.raises(ExecutionError):validator.validate('The title is REPORT023_AI_PLATFORM.')


def test_bilingual_query_keeps_original_subject_and_does_not_invent_numbers():
    state=json.dumps({'current_message':'Thời hạn hội viên trong tài liệu là gì?',
        'state':{'documents':[{'index':1,'document_id':'allowed','title':'Membership policy'}]}})
    raw=json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':
        'Thời hạn hội viên trong tài liệu là gì?\nWhat is the membership validity period?',
        'subject':'Thời hạn hội viên','document_index':1})
    plan=json.loads(PlanValidator(frozenset(evidence_numbers(state)),state).validate(raw))
    assert len(plan['query'].splitlines())==2
    with pytest.raises(ExecutionError):
        PlanValidator(frozenset(evidence_numbers(state)),state).validate(raw.replace('validity period','validity period 99'))


def test_reminder_recovers_user_question_without_trusting_old_assistant_prose():
    state=json.dumps({'state':{'recent_user_requests':['What is the project title?'],
        'pending_question':'A bad old assistant clarification'}})
    plan=bounded_search_plan(state,'I was asking you')
    assert plan.mode=='SEARCH_ASSOCIATION_DOCUMENTS' and plan.account_field is None
    assert 'What is the project title?' in plan.queries
    message=generation_question('I was asking you','I was asking you',state)
    assert 'What is the project title?' in message and 'bad old assistant' not in message


def test_source_followup_retains_original_user_query_without_expanding_a_new_topic():
    from app.features.assistant.assistant_language import reference_queries
    state=json.dumps({'state':{'recent_user_requests':['Tên tiếng Anh của dự án là gì?']}})
    assert reference_queries(['Question about report.docx'],state,True)==[
        'Question about report.docx','Tên tiếng Anh của dự án là gì?']
    assert reference_queries(['A new subject'],state,False)==['A new subject']
    assert reference_queries(['Lời nhắc','English reminder'],state,False,'Tôi hỏi bạn đấy')==[
        'Lời nhắc','Tên tiếng Anh của dự án là gì?']


def test_english_language_name_is_not_a_personal_account_scope_signal():
    from app.features.assistant.assistant_planner import personal_request
    assert not personal_request('Tên đề tài tiếng Anh là gì?')
    assert not personal_request('ten de tai tieng anh la gi')
    assert personal_request('Tôi đang dùng gói nào?')
    assert personal_request('Which membership package am I using?')


def test_english_partial_summary_and_repair_preserve_requested_language():
    inner=JsonTextValidator(AssistantOutputValidator(2000,allow_english=True),allow_plain=True,output_language='en')
    validator=SummaryValidator(inner,True,PARTIAL_SUMMARY_NOTICE_EN)
    answer=validator.validate('The retrieved section describes a research platform.')
    assert answer.startswith('This summarizes only the retrieved portion')
    assert 'English' in validator.repair_instruction


def test_failed_planner_searches_only_existing_document_scope_instead_of_asking_user_to_answer():
    from app.features.assistant.conversations import ConversationService
    from app.features.execution.schemas import ExecutionRequest,Message
    from app.features.advisory.schemas import AssistantRequest
    identity=uuid4()
    class Session:
        async def get(self,*args):
            return SimpleNamespace(id=identity,status='FAILED',provider_id=None,model_id=None)
    @asynccontextmanager
    async def sessions():yield Session()
    service=ConversationService(SimpleNamespace(sessions=sessions),SimpleNamespace())
    execute=AsyncMock(side_effect=ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE,identity))
    state=json.dumps({'current_message':'What is the project title?',
        'state':{'recent_user_requests':[],'grounded_reference':{}}})
    request=AssistantRequest(tenant_id=uuid4(),correlation_id='test',user_message='What is the project title?',
        retrieval_query='title',association_document_ids=('allowed',))
    async def run():
        plan,usage=await service._understand(request,ExecutionRequest(tenant_id=request.tenant_id,
            capability='assistant.understanding',correlation_id='test',messages=(Message(role='user',content=request.user_message),)),state,
            SimpleNamespace(execution=SimpleNamespace(execute=execute)),'fingerprint')
        assert plan.mode=='SEARCH_ASSOCIATION_DOCUMENTS'
        assert plan.queries==('What is the project title?',) and plan.account_field is None
        assert request.association_document_ids==('allowed',) and usage.status=='FAILED'
    asyncio.run(run())
