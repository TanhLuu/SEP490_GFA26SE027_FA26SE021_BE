"""A clarification or legacy wrong tool reply must not replace the document topic."""
import json
from uuid import uuid4
import pytest
from app.core.config import Settings
from app.prompts.registry import PROMPTS
from app.schemas.assistant_account import AssistantAccountGrant
from app.services.assistant_planner import PlanValidator,planning_schema
from app.services.assistant_turn import planning_command
from app.services.errors import ErrorCode,ExecutionError
from app.services.output_validation import evidence_numbers
from test_assistant_turn import Conversations,Grounded,pair,request
from test_assistant_followup_subject import grounded_rows as _grounded_rows


def grounded_rows():
    rows=_grounded_rows()
    rows[0].citations[0]['title']='[DEMO] Cầu nối xanh 2026'
    return rows


def clarification():
    rows=pair('thời gian','Bạn muốn biết thời gian nào?')
    rows[0].turn_kind='dialogue-clarify-v6'
    return rows


def wrong_account():
    rows=pair('thời gian chương trình','Tư cách hội viên có thời hạn đến năm 2029.')
    rows[0].turn_kind='dialogue-account-v2'
    return rows


@pytest.mark.parametrize('intervening',[clarification,wrong_account,
    lambda:wrong_account()+clarification()])
def test_document_topic_survives_clarification_and_wrong_legacy_account_reply(intervening):
    rows=intervening()+grounded_rows()
    command,_,_,state=planning_command(request(),'thời gian chương trình',Settings(_env_file=None),rows)
    assert json.loads(state)['state']['last_answer_source']=='DOCUMENTS'
    assert 'Cầu nối xanh 2026' in command.messages[-1].content
    assert '2029' not in command.messages[-1].content
    assert all(b['properties']['mode']['const']!='READ_MY_ACCOUNT' for b in planning_schema(state)['oneOf'])
    with pytest.raises(ExecutionError):
        PlanValidator(source_text=state).validate('{"mode":"READ_MY_ACCOUNT","field":"EXPIRY"}')


@pytest.mark.parametrize('message',['thời gian chương trình','thời gian','chi phí','khi nào tổ chức'])
def test_anonymous_or_general_question_never_authorizes_private_tool(message):
    _,_,_,state=planning_command(request(),message,Settings(_env_file=None),[])
    assert all(b['properties']['mode']['const']!='READ_MY_ACCOUNT' for b in planning_schema(state)['oneOf'])


@pytest.mark.parametrize('state',['','not-json','[]','null'])
def test_missing_or_malformed_state_cannot_authorize_private_tool(state):
    from app.services.assistant_planner import account_tool_allowed
    assert not account_tool_allowed(state)


def test_explicit_owned_context_can_continue_across_a_clarification():
    owned=pair('Gói của tôi hết hạn khi nào?','Dữ liệu riêng đã được xác minh.')
    owned[0].turn_kind='dialogue-account-v2'
    _,_,_,state=planning_command(request(),'còn bao lâu?',Settings(_env_file=None),clarification()+owned)
    assert json.loads(state)['state']['last_answer_source']=='ACCOUNT'
    assert any(b['properties']['mode']['const']=='READ_MY_ACCOUNT' for b in planning_schema(state)['oneOf'])
    _,_,_,state=planning_command(request(),'còn bao lâu?',Settings(_env_file=None,AI_ASSISTANT_HISTORY_MAX_CHARS=0),owned)
    assert all(b['properties']['mode']['const']!='READ_MY_ACCOUNT' for b in planning_schema(state)['oneOf'])


def test_owned_topic_does_not_receive_older_document_as_the_current_reference():
    owned=pair('Gói của tôi hết hạn khi nào?','Dữ liệu riêng đã được xác minh.')
    owned[0].turn_kind='dialogue-account-v2'
    _,_,_,state=planning_command(request(),'còn bao lâu?',Settings(_env_file=None),owned+grounded_rows())
    value=json.loads(state)['state']
    assert value['last_answer_source']=='ACCOUNT' and 'grounded_reference' not in value


async def test_social_message_after_documents_never_gets_rewritten_into_a_document_query():
    grounded=Grounded(['{"mode":"ANSWER_DIRECTLY","act":"ACK"}'])
    result=await Conversations()._semantic_run(request(),'company','cảm ơn',grounded,None,
        PROMPTS['assistant.grounded.v7'],'identity',2,grounded_rows(),None,None)
    assert result.content=='Rất vui được hỗ trợ bạn!' and result.total_tokens==14
    assert not grounded.retriever.calls
    assert len(grounded.execution.calls)==1
    assert 'Cầu nối xanh 2026' not in grounded.execution.calls[0].messages[-1].content
    assert 'Cầu nối xanh 2026' not in result.content


async def test_explicit_personal_package_request_is_not_rewritten_as_the_program(monkeypatch):
    from datetime import datetime,timezone
    from app.schemas.assistant_account import AssistantAccountContext
    command=request(owner_tool=AssistantAccountGrant(company_id=uuid4(),ticket='synthetic-scope-ticket'))
    reads=[]
    async def read(*args):
        reads.append(1)
        return AssistantAccountContext(tenant_id=command.tenant_id,external_actor_id=command.external_actor_id,
            company_id=command.owner_tool.company_id,observed_at=datetime.now(timezone.utc),
            membership_status='ACTIVE',package_ends_at=datetime(2027,11,21,tzinfo=timezone.utc))
    monkeypatch.setattr('app.services.assistant_account_client.read_account',read)
    grounded=Grounded(['{"mode":"READ_MY_ACCOUNT","field":"PACKAGE_EXPIRY"}'])
    result=await Conversations()._semantic_run(command,'company','Gói của tôi hết hạn khi nào?',grounded,None,
        PROMPTS['assistant.grounded.v7'],'identity',2,grounded_rows(),None,None)
    assert reads==[1] and result.total_tokens==14 and '21/11/2027' in result.content
    assert 'Cầu nối xanh 2026' not in grounded.execution.calls[0].messages[-1].content
    assert 'synthetic-scope-ticket' not in ''.join(m.content for m in grounded.execution.calls[0].messages)


@pytest.mark.parametrize('raw',[
    '{"action":"OTHER","query":"ignored"}',
    '{"action":"SEARCH"}',
    '{"action":"READ_MY_ACCOUNT","field":"EXPIRY"}',
])
def test_reference_resolver_cannot_invoke_private_tools_or_attach_hidden_fields(raw):
    from app.services.assistant_reference import ReferenceValidator
    with pytest.raises(ExecutionError):ReferenceValidator(frozenset(),reference_state()).validate(raw)


def test_reference_query_without_a_quoted_subject_returns_to_classification():
    from app.services.assistant_reference import ReferenceValidator
    value=ReferenceValidator(frozenset(),reference_state()).validate('{"query":"thời gian"}')
    assert json.loads(value)=={'action':'OTHER'}


def test_reference_query_keeps_the_name_year_before_question_punctuation():
    from app.services.assistant_reference import ReferenceValidator
    state=reference_state()
    value=ReferenceValidator(frozenset(evidence_numbers(state)),state).validate(
        '{"query":"Thời gian diễn ra chương trình Cầu nối xanh 2026?"}')
    assert json.loads(value)['subject']=='Cầu nối xanh 2026'


def test_routing_topic_is_stable_when_the_previous_answer_is_rephrased():
    from app.services.assistant_reference import reference_messages
    first=json.loads(reference_state());second=json.loads(reference_state())
    second['state']['grounded_reference']['reply']='Hiệp hội có chương trình Cầu nối xanh 2026, diễn ra vào 09:00.'
    one=json.loads(reference_messages(json.dumps(first,ensure_ascii=False))[-1].content)
    two=json.loads(reference_messages(json.dumps(second,ensure_ascii=False))[-1].content)
    assert one==two and one['topic']=='[DEMO] Cầu nối xanh 2026'
    assert '09:00' not in json.dumps(two,ensure_ascii=False)


def test_document_identity_survives_an_answer_that_does_not_repeat_the_name():
    from app.services.assistant_reference import reference_messages
    rows=grounded_rows();rows[0].content='Buổi kết nối diễn ra lúc 09:00.'
    _,_,_,state=planning_command(request(),'thời gian chương trình',Settings(_env_file=None),rows)
    payload=json.loads(reference_messages(state)[-1].content)
    assert payload['topic']=='[DEMO] Cầu nối xanh 2026'
    value=PlanValidator(frozenset(evidence_numbers(state)),state).validate(json.dumps({
        'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':'Thời gian chương trình Cầu nối xanh 2026?',
        'subject':'Cầu nối xanh 2026'},ensure_ascii=False))
    assert json.loads(value)['subject']=='Cầu nối xanh 2026'


def test_a_different_explicit_year_does_not_inherit_the_old_program():
    from app.services.assistant_reference import ReferenceValidator
    value=json.loads(reference_state());value['current_message']='Quy định hội phí năm 2027?'
    state=json.dumps(value,ensure_ascii=False)
    result=ReferenceValidator(frozenset(evidence_numbers(state)),state).validate(
        '{"query":"Quy định hội phí của chương trình Cầu nối xanh 2026 cho năm 2027?"}')
    assert json.loads(result)=={'action':'OTHER'}


@pytest.mark.parametrize('available',[True,False])
async def test_long_followup_gets_context_first_and_cannot_read_account_on_missing_documents(monkeypatch,available):
    async def forbidden(*args):raise AssertionError('Program time must not read membership expiry')
    monkeypatch.setattr('app.services.assistant_account_client.read_account',forbidden)
    message='cho biết thời gian của chương trình vừa nói rõ hơn'
    output=json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','subject':'Cầu nối xanh 2026',
        'query':'Thời gian chương trình Cầu nối xanh 2026?'},ensure_ascii=False)
    grounded=Grounded(['{"mode":"ASK_CLARIFICATION"}',output,'Hồ sơ được phản hồi trong hai ngày làm việc.'])
    if not available:
        async def missing(*args,**kwargs):raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
        grounded.prepare=missing
    command=request(no_evidence_message='Chưa tìm được thời gian trong tài liệu.',
        owner_tool=AssistantAccountGrant(company_id=uuid4(),ticket='synthetic-scope-ticket'))
    result=await Conversations()._semantic_run(command,'company',message,grounded,None,
        PROMPTS['assistant.grounded.v7'],'identity',6,wrong_account()+clarification()+grounded_rows(),None,None)
    first=grounded.execution.calls[1]
    assert 'Cầu nối xanh 2026' in first.messages[-1].content
    assert len([c for c in grounded.execution.calls if c.capability=='assistant.understanding'])==2
    assert grounded.execution.calls[0].idempotency_key!=first.idempotency_key
    assert result.total_tokens==(28 if not available else 42)
    assert result.no_evidence==(not available)
    assert '2029' not in result.content


def reference_state():
    return json.dumps({'current_message':'thời gian','state':{'last_answer_source':'DOCUMENTS',
        'grounded_reference':{
            'reply':'Chương trình Cầu nối xanh 2026 của Hiệp hội Doanh nghiệp Hòa Bình hỗ trợ hội viên.',
            'cited_text':'[DEMO] Cầu nối xanh 2026\nChương trình Cầu nối xanh 2026. Hiệp hội Doanh nghiệp Hòa Bình.'}}},ensure_ascii=False)


def test_compound_subject_uses_quoted_program_name_instead_of_rejecting_valid_followup():
    state=reference_state()
    raw=json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS',
        'query':'Thời gian chương trình Cầu nối xanh 2026 của Hiệp hội Doanh nghiệp Hòa Bình?',
        'subject':'Chương trình Cầu nối xanh 2026 của Hiệp hội Doanh nghiệp Hòa Bình'},ensure_ascii=False)
    value=json.loads(PlanValidator(frozenset(evidence_numbers(state)),state).validate(raw))
    assert value['subject']=='Cầu nối xanh 2026'
    assert 'Hiệp hội Doanh nghiệp Hòa Bình' in value['query']


@pytest.mark.parametrize('subject',[
    'Chương trình Cầu nối xanh 2030 của Hiệp hội Doanh nghiệp Hòa Bình',
    'Chương trình Cầu nối xanh 2026 mã 9999',
    'Chương trình Cầu nối biển 2026',
])
def test_subject_normalization_cannot_drop_numbers_or_invent_a_program(subject):
    state=reference_state()
    raw=json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':subject,'subject':subject},ensure_ascii=False)
    # Even another permitted number in context cannot be dropped to match a name.
    allowed=evidence_numbers(state)|evidence_numbers(subject)
    with pytest.raises(ExecutionError):PlanValidator(frozenset(allowed),state).validate(raw)


async def test_paid_invalid_current_plan_can_still_resolve_the_document_without_an_extra_repair():
    from contextlib import asynccontextmanager
    from types import SimpleNamespace
    failed_id=uuid4()
    receipt=SimpleNamespace(id=failed_id,status='FAILED',provider_id=uuid4(),model_id=uuid4(),
        input_tokens=20,output_tokens=10,total_tokens=30)
    @asynccontextmanager
    async def sessions():
        async def get(*args):return receipt
        yield SimpleNamespace(get=get)
    service=Conversations();service.database=SimpleNamespace(sessions=sessions)
    grounded=Grounded(['{"query":"Thông tin chi tiết chương trình Cầu nối xanh 2026?"}',
        'Hồ sơ được phản hồi trong hai ngày làm việc.'])
    original=grounded.execution.execute;calls=[]
    async def execute(command,**kwargs):
        calls.append((command,kwargs))
        if len(calls)==1:raise ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE,failed_id)
        return await original(command,**kwargs)
    grounded.execution.execute=execute
    result=await service._semantic_run(request(),'company','nói rõ hơn',grounded,None,
        PROMPTS['assistant.grounded.v7'],'identity',2,grounded_rows(),None,None)
    assert result.total_tokens==58 and result.output_repaired
    assert len(calls)==3 and 'hai ngày' in result.content
    assert all(not options['repair_invalid_output'] for _,options in calls[1:])
