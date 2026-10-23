"""Association-only replies, trusted identity, no broad generator or cross-tenant facts."""
import json
from contextlib import asynccontextmanager
from types import SimpleNamespace as Row
from uuid import uuid4

import pytest
from usage_policy_helpers import PolicySettings as Settings
from app.prompts.registry import PROMPTS
from app.services.assistant_planner import parse_plan,PLAN_SCHEMA
from app.services.assistant_planner import PlanValidator,planning_schema
from app.services.assistant_scope import association_name,scope_response
from app.services.assistant_turn import planning_command
from app.services.errors import ExecutionError
from test_assistant_turn import Conversations,Grounded,pair,request


@pytest.mark.parametrize('mode,act,phrase',[
    ('ANSWER_DIRECTLY','GREETING','Xin chào!'),
    ('ANSWER_DIRECTLY','ACK','Rất vui'),
    ('ANSWER_DIRECTLY','CLOSE','Tạm biệt'),
    ('ANSWER_DIRECTLY','HELP','dựa trên tài liệu'),
    ('ANSWER_DIRECTLY','IDENTITY','hiệp hội bạn đang chọn'),
    ('OUT_OF_SCOPE',None,'ngoài phạm vi'),
])
async def test_social_scope_responses_are_not_generated_or_retrieved(mode,act,phrase,monkeypatch):
    async def forbidden(*args):raise AssertionError('No account read for social/scope reply')
    monkeypatch.setattr('app.services.assistant_account_client.read_account',forbidden)
    value={'mode':mode}
    if act:value['act']=act
    grounded=Grounded([json.dumps(value)])
    service=Conversations()
    result=await service._semantic_run(request(),'company','xin chào' if act=='GREETING' else 'Nội dung',grounded,
        None,PROMPTS['assistant.grounded.v7'],'identity',2,
        pair('Tạo hiệp hội','OLD_INVENTED_GUIDANCE: Quy trình thành lập gồm tám bước'),None,None)
    assert phrase in result.content
    assert 'chào lại' not in result.content.casefold() and 'OLD_INVENTED' not in result.content
    assert not grounded.retriever.calls and not result.citations
    assert len(service.saved)==1


async def test_identity_comes_only_from_active_unexpired_platform_profile_for_this_tenant():
    tenant=uuid4();seen=[]
    class Session:
        async def scalar(self,statement):
            seen.append(statement)
            params=statement.compile().params
            assert tenant in params.values() and str(tenant) in params.values()
            assert 'ASSOCIATION_PROFILE' in params.values() and 'profile' in params.values()
            sql=str(statement)
            assert 'expires_at > now()' in sql and sql.count('is_active IS true')==2
            assert 'ai_context_chunks' not in sql
            return 'Hiệp hội A [liên kết](https://invalid.example)'
    @asynccontextmanager
    async def sessions():yield Session()
    database=Row(sessions=sessions)
    name=await association_name(database,tenant)
    assert name.startswith('Hiệp hội A') and r'\[' in name and r'\(' in name
    response=await scope_response(database,Row(tenant_id=tenant),'ANSWER_DIRECTLY','IDENTITY')
    assert 'Hiệp hội A' in response and len(seen)==2


async def test_missing_platform_profile_does_not_invent_identity_or_use_a_document_title():
    class Session:
        async def scalar(self,statement):return None
    @asynccontextmanager
    async def sessions():yield Session()
    body=await scope_response(Row(sessions=sessions),request(),'ANSWER_DIRECTLY','IDENTITY')
    assert 'bạn đang chọn trên màn hình' in body and 'Hòa Bình' not in body


@pytest.mark.parametrize('raw',[
    {'mode':'GIVE_GENERAL_GUIDANCE','depends':'CURRENT_REQUEST'},
    {'mode':'ANSWER_DIRECTLY','act':'CHAT'},
    {'mode':'OUT_OF_SCOPE','query':'Kiến thức chung'},
])
def test_removed_general_guidance_and_unbounded_chat_are_not_accepted(raw):
    with pytest.raises(ExecutionError):parse_plan(json.dumps(raw))
    assert 'GIVE_GENERAL_GUIDANCE' not in json.dumps(PLAN_SCHEMA)


async def test_document_advice_always_loads_current_allowed_evidence():
    message='Theo tài liệu, tham gia chương trình Kết nối mùa thu cần cân nhắc gì?'
    output=json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','subject':'Kết nối mùa thu','query':message},ensure_ascii=False)
    grounded=Grounded([output,'Hồ sơ được phản hồi trong hai ngày làm việc.'])
    result=await Conversations()._semantic_run(request(),'company',message,grounded,None,
        PROMPTS['assistant.grounded.v7'],'identity',0,[],None,None)
    assert len(grounded.retriever.calls)==1
    assert grounded.retriever.calls[0].association_document_ids==('document',)


async def test_empty_document_followup_does_not_recover_to_private_expiry(monkeypatch):
    from app.services.errors import ErrorCode
    from app.schemas.assistant_account import AssistantAccountGrant
    async def forbidden(*args):raise AssertionError('Document follow-up must not read account')
    monkeypatch.setattr('app.services.assistant_account_client.read_account',forbidden)
    rows=pair('Chương trình Kết nối mùa thu là gì?', 'Chương trình Kết nối mùa thu dành cho hội viên.')
    rows[0].citations=[{'title':'Kết nối mùa thu','excerpt':rows[0].content}]
    grounded=Grounded(['{"mode":"ASK_CLARIFICATION"}',json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS',
        'query':'Hạn đăng ký chương trình Kết nối mùa thu?', 'subject':'Kết nối mùa thu'},ensure_ascii=False)])
    async def missing(*args,**kwargs):raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
    grounded.prepare=missing
    service=Conversations()
    command=request(no_evidence_message='Hiện chưa tìm được thông tin trong tài liệu.',
        owner_tool=AssistantAccountGrant(company_id=uuid4(),ticket='synthetic-test-grant'))
    result=await service._semantic_run(command,'company','đến khi nào?',grounded,None,
        PROMPTS['assistant.grounded.v7'],'identity',2,rows,None,None)
    assert result.no_evidence and result.content==command.no_evidence_message
    assert len(grounded.execution.calls)==2 and len(service.saved)==1


def test_unsourced_old_assistant_question_never_sets_a_pending_business_task():
    rows=pair('Bạn có tư vấn hiệp hội không?','Tôi hướng dẫn thành lập hiệp hội. Bạn muốn biết quy trình không?')
    _,_,_,state=planning_command(request(),'quy trình như nào?',Settings(_env_file=None),rows)
    value=json.loads(state)['state']
    assert value['pending_question'] is None and 'grounded_reference' not in value
    assert 'thành lập hiệp hội' not in '\n'.join(value['recent_user_requests'])


async def test_conflict_when_persisting_scope_reply_is_not_reported_as_success():
    class Conflict(Conversations):
        async def reuse(self,*args,**kwargs):return None
    with pytest.raises(ExecutionError):
        await Conflict()._semantic_run(request(),'company','xin chào',Grounded(['{"mode":"ANSWER_DIRECTLY","act":"GREETING"}']),
            None,PROMPTS['assistant.grounded.v7'],'identity',0,[],None,None)


@pytest.mark.parametrize('message,allowed',[
    ('đến khi nào?',False),('bao nhiêu?',False),('Gói của tôi đến khi nào?',True)])
def test_document_followup_cannot_silently_invoke_private_account_tool(message,allowed):
    state=json.dumps({'current_message':message,'state':{'last_answer_source':'DOCUMENTS'}},ensure_ascii=False)
    modes={branch['properties']['mode']['const'] for branch in planning_schema(state)['oneOf']}
    account=next(b for b in planning_schema(state)['oneOf'] if b['properties']['mode']['const']=='READ_MY_ACCOUNT')
    assert ('EXPIRY' in account['properties']['field']['enum'])==allowed
    raw='{"mode":"READ_MY_ACCOUNT","field":"EXPIRY"}'
    if allowed:PlanValidator(source_text=state).validate(raw)
    else:
        with pytest.raises(ExecutionError):PlanValidator(source_text=state).validate(raw)


def test_active_package_and_membership_expiries_are_not_interchangeable():
    from datetime import datetime,timezone
    from app.schemas.assistant_account import AssistantAccountContext
    from app.services.assistant_account import account_response
    context=AssistantAccountContext(tenant_id=uuid4(),external_actor_id='owner',company_id=uuid4(),
        observed_at=datetime.now(timezone.utc),membership_status='ACTIVE',package_name='Gói hiện tại',
        package_ends_at=datetime(2026,11,21,tzinfo=timezone.utc),
        membership_ends_at=datetime(2028,10,21,tzinfo=timezone.utc))
    text,missing=account_response(context,'PACKAGE_EXPIRY')
    assert not missing and '21/11/2026' in text and '2028' not in text
    text,missing=account_response(context,'EXPIRY')
    assert not missing and '21/10/2028' in text
    text,missing=account_response(context.model_copy(update={'package_ends_at':None}),'PACKAGE_EXPIRY')
    assert missing and '2028' not in text
