from datetime import datetime,timezone
from decimal import Decimal
from types import SimpleNamespace
import json
import asyncio
from unittest.mock import AsyncMock,patch
from uuid import uuid4
import pytest
from app.features.assistant.assistant_account import account_response
from app.features.assistant.assistant_reference import reference_messages

def test_account_overview_distinguishes_current_catalog_price_from_payment_and_dates():
    context=SimpleNamespace(package_name='Gói A',packages=(SimpleNamespace(name='Gói A',price=Decimal('125000.50'),billing_cycle='MONTHLY',benefits=()),),
        package_ends_at=datetime(2027,1,1,tzinfo=timezone.utc),membership_ends_at=datetime(2027,2,1,tzinfo=timezone.utc),membership_fee_status='PAID')
    text,missing=account_response(context,'OVERVIEW')
    assert not missing
    assert '125.000,5 đồng/tháng' in text and 'không phải xác nhận số tiền' in text
    assert '01/01/2027' in text and '01/02/2027' in text
    context.packages=()
    assert 'chưa xác định được giá niêm yết' in account_response(context,'OVERVIEW')[0]
    context.packages=(SimpleNamespace(name='Gói A',price=Decimal(10),billing_cycle='YEARLY',benefits=()),)*2
    assert 'chưa xác định được giá niêm yết' in account_response(context,'OVERVIEW')[0]

def test_document_reference_sees_prior_user_request_without_reusing_old_answer_as_evidence():
    state=json.dumps({'current_message':'Tiếng việt là gì','state':{'recent_user_requests':['Tên đề tài tiếng Anh là gì'],
        'grounded_reference':{'document_title':'Research document','reply':'An old generated claim'},'offered_choices':[]}})
    payload=json.loads(reference_messages(state)[-1].content)
    assert payload['previous_user_requests']==['Tên đề tài tiếng Anh là gì']
    assert payload['current_message']=='Tiếng việt là gì'
    assert 'An old generated claim' not in reference_messages(state)[-1].content

@pytest.mark.parametrize('field',['EXPIRY','PACKAGE_EXPIRY'])
def test_expiry_selectors_preserve_both_distinct_dates_and_do_not_fill_missing_package_date(field):
    context=SimpleNamespace(package_name='Gói A',packages=(),package_ends_at=datetime(2027,1,1,tzinfo=timezone.utc),
        membership_ends_at=datetime(2027,2,1,tzinfo=timezone.utc),membership_fee_status=None)
    text,missing=account_response(context,field)
    assert not missing and '01/01/2027' in text and '01/02/2027' in text
    context.package_ends_at=None
    text,missing=account_response(context,field)
    assert 'chưa kiểm tra được ngày kết thúc gói' in text and '01/02/2027' in text

@pytest.mark.parametrize('question',['Thời hạn đến khi nào','Bao giờ hết hạn','When does it expire?'])
@pytest.mark.parametrize('prior_kind,prior_question',[('dialogue-account-v2','Tôi dùng gói gì'),('dialogue-account-v3','Thời hạn đến khi nào'),('dialogue-account-v5','Giá')])
def test_account_followup_reaches_semantic_planner_with_owned_history(question,prior_kind,prior_question):
    from app.core.config import Settings
    from app.features.assistant.conversations import ConversationService
    from app.features.advisory.schemas import AssistantRequest
    from app.features.execution.schemas import ExecutionResult
    from app.features.assistant.assistant_planner import TurnPlan
    from app.prompts.registry import PROMPTS
    settings=SimpleNamespace(**Settings().model_dump())
    settings.conversation_history_max_chars=4000;settings.conversation_input_max_chars=20000
    service=ConversationService(None,settings)
    service._source_target=AsyncMock(return_value=('OTHER',ExecutionResult(None,'SUCCEEDED',None,None)))
    old=uuid4();result=ExecutionResult(uuid4(),'SUCCEEDED',None,None,content='typed date')
    history=[SimpleNamespace(role='ASSISTANT',execution_id=old,content='Bạn đang sử dụng gói A.',citations=(),turn_kind=prior_kind),
        SimpleNamespace(role='USER',execution_id=old,content=prior_question)]
    request=AssistantRequest(tenant_id=uuid4(),correlation_id='expiry-regression',user_message=question,
        retrieval_query=question,association_document_ids=('allowed',),source_types=('ASSOCIATION_DOCUMENT',))
    async def understand(request,command,state,*args,**kwargs):
        value=json.loads(state)['state']
        assert value['last_answer_source']=='ACCOUNT' and prior_question in value['recent_user_requests']
        return TurnPlan('READ_MY_ACCOUNT',account_field='EXPIRY'),result
    async def documents(grounded,request,command,state):return command,state
    service._understand=understand;service._account_turn=AsyncMock(return_value=result)
    async def run():
        with patch('app.features.assistant.conversations.planning_documents',documents):
            actual=await service._semantic_run(request,'company',question,SimpleNamespace(),None,
                PROMPTS['assistant.grounded.v9'],'fingerprint',0,history,None,None)
        assert actual is result
        service._account_turn.assert_awaited_once()
    asyncio.run(run())

def test_benefits_only_describe_unique_current_package_with_limits():
    benefit=lambda name,included,limit:SimpleNamespace(name=name,included=included,limit=limit,unit='lượt')
    current=SimpleNamespace(name='Gói A',benefits=(benefit('Chat',True,50),benefit('Reports',True,None),benefit('Hidden',False,999)))
    other=SimpleNamespace(name='Gói B',benefits=(benefit('Other package only',True,9999),))
    context=SimpleNamespace(package_name='Gói A',packages=(other,current),package_ends_at=None,membership_ends_at=None,membership_fee_status=None)
    text,missing=account_response(context,'BENEFITS')
    assert not missing and 'Chat: 50 lượt' in text and 'Reports: không giới hạn' in text
    assert 'Hidden' not in text and 'Other package only' not in text
    context.packages=(other,)
    assert account_response(context,'BENEFITS')[1]
    assert '9999' not in account_response(context,'BENEFITS')[0]
    context.packages=(current,current)
    assert account_response(context,'BENEFITS')[1]

def test_a_renamed_package_keeps_the_benefits_and_price_the_member_paid_for():
    benefit=lambda name,limit:SimpleNamespace(name=name,included=True,limit=limit,unit='lượt')
    today=SimpleNamespace(name='Hội viên Tiêu chuẩn',price=Decimal(2000),billing_cycle='YEARLY',benefits=(benefit('Kết nối',30),))
    context=SimpleNamespace(package_name='Hội viên tiêu chuẩn',packages=(today,),package_ends_at=None,membership_ends_at=None,membership_fee_status=None)
    text,missing=account_response(context,'BENEFITS')
    assert not missing and 'Kết nối: 30 lượt' in text
    assert '(gói bạn đang dùng)' in account_response(context,'PACKAGES')[0]
    context.current_package=SimpleNamespace(name='Hội viên tiêu chuẩn',price=Decimal(1500),billing_cycle='YEARLY',benefits=(benefit('Kết nối',20),))
    assert 'Kết nối: 20 lượt' in account_response(context,'BENEFITS')[0]
    assert 'thời điểm bạn đăng ký: 1.500 đồng/năm' in account_response(context,'PRICE')[0]

@pytest.mark.parametrize('different_document',[False,True])
def test_document_context_stops_at_prior_account_or_other_document(different_document):
    from app.features.assistant.assistant_turn import planning_command
    from app.features.advisory.schemas import AssistantRequest
    from app.core.config import Settings
    settings=SimpleNamespace(**Settings().model_dump())
    settings.assistant_history_max_chars=12000;settings.conversation_history_max_chars=12000;settings.conversation_input_max_chars=30000
    history=[]
    for question,doc in [('Tên tiếng Anh là gì','current'),('Tóm tắt tài liệu','current'),('Thời hạn đến khi nào','older' if different_document else None)]:
        identity=uuid4();citations=[dict(title='Research reference',excerpt='Research reference\nProject name from source.',external_document_id=doc)] if doc else []
        history.extend((SimpleNamespace(role='ASSISTANT',execution_id=identity,content='A bounded answer about the research reference document from the cited source.',citations=citations,turn_kind='v9' if doc else 'dialogue-account-v4'),
            SimpleNamespace(role='USER',execution_id=identity,content=question)))
    request=AssistantRequest(tenant_id=uuid4(),correlation_id='topic-regression',user_message='Tiếng Việt',retrieval_query='Tiếng Việt',association_document_ids=('current',))
    _,_,_,state=planning_command(request,'Tiếng Việt',settings,history)
    value=json.loads(state)['state']
    assert value['recent_user_requests']==['Tóm tắt tài liệu','Tên tiếng Anh là gì']
    assert 'Thời hạn' not in json.dumps(reference_messages(state),default=lambda m:m.model_dump(),ensure_ascii=False)
    from app.features.assistant.assistant_language import generation_question
    assert 'Thời hạn' not in generation_question('Tiếng Việt','Tên tiếng Việt của dự án là gì',state)

@pytest.mark.parametrize('operation',['ANSWER','SUMMARIZE_DOCUMENT'])
def test_reference_operation_follows_resolved_request_not_stale_standalone_guess(operation):
    from app.features.assistant.assistant_reference import ReferenceValidator
    from app.features.assistant.assistant_planner import parse_plan
    state=json.dumps({'current_message':'Tiếng Việt','state':{'recent_user_requests':['Tóm tắt tài liệu','Tên tiếng Anh là gì'],
        'grounded_reference':{'reply':'Báo cáo dự án Nghiên cứu mùa xuân','cited_text':'Báo cáo dự án Nghiên cứu mùa xuân'}}})
    raw=json.dumps({'query':'Tên tiếng Việt trong Báo cáo dự án Nghiên cứu mùa xuân là gì','operation':operation})
    result=parse_plan(ReferenceValidator(frozenset(),state).validate(raw))
    assert result.operation==operation

def test_reference_rejects_unknown_operation_even_when_not_resolving_a_query():
    from app.features.assistant.assistant_reference import ReferenceValidator
    from app.core.errors import ExecutionError
    with pytest.raises(ExecutionError):
        ReferenceValidator(frozenset(),'{}').validate('{"query":null,"operation":"EXECUTE_TOOL"}')

@pytest.mark.parametrize('cycle,label',[('MONTHLY','tháng'),('YEARLY','năm')])
def test_price_is_current_catalog_amount_and_cycle_not_payment_status(cycle,label):
    offer=SimpleNamespace(name='Gói A',price=Decimal('250000.50'),billing_cycle=cycle,benefits=())
    context=SimpleNamespace(package_name='Gói A',packages=(offer,),package_ends_at=None,membership_ends_at=None,membership_fee_status='PAID')
    text,missing=account_response(context,'PRICE')
    assert not missing and f'250.000,5 đồng/{label}' in text and 'không phải xác nhận số tiền' in text
    assert 'Hóa đơn hội phí' not in text
    paid,missing=account_response(context,'FEE')
    assert not missing and 'đã thanh toán' in paid and '250.000' not in paid
    context.packages=()
    text,missing=account_response(context,'PRICE')
    assert missing and 'chưa xác định được giá niêm yết' in text and '250.000' not in text

def test_new_price_field_requires_owned_account_scope():
    from app.features.assistant.assistant_planner import PlanValidator,parse_plan
    from app.core.errors import ExecutionError
    raw='{"mode":"READ_MY_ACCOUNT","field":"PRICE"}'
    owned=json.dumps({'current_message':'Giá','state':{'last_answer_source':'ACCOUNT'}})
    assert parse_plan(PlanValidator(frozenset(),owned).validate(raw)).account_field=='PRICE'
    unowned=json.dumps({'current_message':'Giá','state':{'last_answer_source':'DOCUMENTS'}})
    with pytest.raises(ExecutionError):PlanValidator(frozenset(),unowned).validate(raw)
