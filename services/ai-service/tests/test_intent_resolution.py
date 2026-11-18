"""Ambiguous or failed intent cannot trigger arbitrary cross-document answers."""
import asyncio
import json
from contextlib import asynccontextmanager
from types import SimpleNamespace
from unittest.mock import AsyncMock,patch
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode,ExecutionError
from app.features.advisory.schemas import AssistantRequest
from app.features.assistant.assistant_documents import explicit_document_choice
from app.features.assistant.assistant_planner import parse_plan,planner_payload
from app.features.assistant.assistant_policy import DOCUMENT_PROMPT
from app.features.assistant.assistant_scope import scope_response
from app.features.assistant.conversations import ConversationService
from app.features.assistant.document_operations import OPERATION_PROMPT,SOCIAL_PROMPT
from app.features.assistant.intent_router import ROUTING_PROMPT,ROUTING_VALIDATOR,routing_messages
from app.features.assistant.planner_contract import QueryPlanValidator,planner_prefix
from app.features.execution.output_validation import evidence_numbers
from app.features.execution.schemas import ExecutionRequest,ExecutionResult,Message
from app.features.entitlement.usage_policy import apply_configuration
from app.features.entitlement.usage_policy_schemas import DEFAULT_USAGE_CONFIGURATION


DOCS=[dict(index=1,document_id='research',title='Research registration'),
      dict(index=2,document_id='restaurant',title='Restaurant handbook'),
      dict(index=3,document_id='membership',title='Membership rules'),
      dict(index=4,document_id='event',title='Autumn networking program')]


def state(message='Information',**changes):
    return json.dumps(dict(current_message=message,state=dict(recent_user_requests=[],pending_question=None,
        topic_hint=None,documents=DOCS)|changes))


def request(message='Information'):
    return AssistantRequest(tenant_id=uuid4(),correlation_id='intent-tests',user_message=message,
        retrieval_query=message,source_types=('ASSOCIATION_DOCUMENT',),
        association_document_ids=tuple(d['document_id'] for d in DOCS))


def test_scope_decision_does_not_receive_catalog_or_old_assistant_claims():
    payload=state(grounded_reference=dict(reply='UNSUPPORTED_OLD_ANSWER',cited_text='UNRELATED_RETRIEVED_TOPIC'),
        recent_user_requests=['Earlier real user question'])
    current=json.loads(routing_messages(payload)[-1].content)
    assert current['prior_user_requests']==['Earlier real user question']
    assert 'UNSUPPORTED_OLD_ANSWER' not in json.dumps(current) and 'UNRELATED_RETRIEVED_TOPIC' not in json.dumps(current)
    assert 'Research registration' not in json.dumps(current)


@pytest.mark.parametrize('value',['{"route":"READ_ACCOUNT"}','{"route":"DOCUMENTS","query":"invented"}',
    '{"route":"CLARIFY","route":"DOCUMENTS"}','[]','{"route":{}}'])
def test_scope_contract_cannot_introduce_new_tools_or_extra_fields(value):
    with pytest.raises(ExecutionError):ROUTING_VALIDATOR.validate(value)


@pytest.mark.parametrize('route,mode',[('CLARIFY','ASK_CLARIFICATION'),('ACCOUNT','OUT_OF_SCOPE')])
@pytest.mark.asyncio
async def test_no_query_planning_or_source_read_after_clarify_or_account_route(route,mode):
    item=request();payload=state()
    async def execute(command,**kw):
        assert kw['prompt']==ROUTING_PROMPT
        assert command.idempotency_key is None
        return ExecutionResult(uuid4(),'SUCCEEDED',None,None,content=json.dumps({'route':route}))
    execution=SimpleNamespace(execute=AsyncMock(side_effect=execute))
    service=ConversationService(None,Settings())
    command=ExecutionRequest(tenant_id=item.tenant_id,capability='assistant.understanding',correlation_id='intent-tests',
        messages=[Message(role='user',content='Information')],idempotency_key='internal-planning-key')
    plan,_=await service._understand(item,command,payload,SimpleNamespace(execution=execution),'fingerprint')
    assert plan.mode==mode and not plan.queries and execution.execute.await_count==1


@pytest.mark.parametrize('route',['CLARIFY','ACCOUNT'])
@pytest.mark.asyncio
async def test_actual_turn_never_reads_documents_for_clarification_or_account(route):
    item=request();service=ConversationService(None,apply_configuration(Settings(),DEFAULT_USAGE_CONFIGURATION))
    usage=ExecutionResult(uuid4(),'SUCCEEDED',None,None)
    execution=SimpleNamespace(execute=AsyncMock(return_value=ExecutionResult(uuid4(),'SUCCEEDED',None,None,
        content=json.dumps({'route':route}))))
    service.reuse=AsyncMock(return_value=usage)
    async def catalog(_grounded,_request,command,payload):
        data=json.loads(payload);data['state']['documents']=DOCS
        return command,json.dumps(data)
    with patch('app.features.assistant.conversations.planning_documents',side_effect=catalog), \
         patch('app.features.assistant.conversations.read_documents',AsyncMock()) as read:
        result=await service._semantic_run(item,'company',item.user_message,SimpleNamespace(execution=execution),None,
            DOCUMENT_PROMPT,'fingerprint',0,[],None,None)
    read.assert_not_awaited()
    assert result.citations==() and result.retrieved_chunk_count==0
    content=service.reuse.call_args.args[5].content
    if route=='CLARIFY':assert 'Research registration' in content and '?' in content
    else:assert 'current plan' in content or 'tài khoản' in content


def test_followup_binds_to_named_catalog_source_not_an_unrelated_model_index():
    message='What are the conditions for Autumn networking program?'
    payload=state(message)
    raw=json.dumps(dict(query=message,subject='Autumn networking program',document_indices=[3]))
    plan=parse_plan(QueryPlanValidator('ANSWER',frozenset(evidence_numbers(payload)),payload).validate(raw))
    assert plan.document_indices==(4,) and plan.operation=='ANSWER'
    for indices in ([999],[True],[4,4]):
        with pytest.raises(ExecutionError):
            QueryPlanValidator('ANSWER',frozenset(evidence_numbers(payload)),payload).validate(json.dumps(
                dict(query=message,subject='Autumn networking program',document_indices=indices)))


def test_provider_cannot_change_operation_or_invent_a_subject_or_number():
    payload=state('What does the report describe?')
    validate=QueryPlanValidator('ANSWER',frozenset(evidence_numbers(payload)),payload)
    base=dict(query='What does the report describe?',subject='report',document_indices=[1])
    assert parse_plan(validate.validate(json.dumps(base))).operation=='ANSWER'
    for data in (base|{'operation':'SUMMARIZE_DOCUMENT'},base|{'query':'What does the report describe? 999'},
                 base|{'query':'','subject':''}):
        with pytest.raises(ExecutionError):validate.validate(json.dumps(data))


@pytest.mark.parametrize('mode,operation',[('DOCUMENTS','EXPLAIN'),('SOCIAL','ACK')])
@pytest.mark.asyncio
async def test_scope_then_operation_then_source_selection_has_separate_contracts(mode,operation):
    message='Explain Membership rules';payload=state(message);item=request(message)
    calls=[]
    async def execute(command,**kw):
        calls.append(kw['prompt'].version)
        if kw['prompt']==ROUTING_PROMPT:raw={'route':mode}
        elif kw['prompt'] in (OPERATION_PROMPT,SOCIAL_PROMPT):raw={'operation':operation}
        else:
            assert json.loads(command.messages[-1].content)['requested_operation']==operation
            raw=dict(query=message,subject='Membership rules',document_indices=[3])
        return ExecutionResult(uuid4(),'SUCCEEDED',None,None,content=kw['validator'].validate(json.dumps(raw)))
    command=ExecutionRequest(tenant_id=item.tenant_id,capability='assistant.understanding',correlation_id='intent-tests',
        messages=[*planner_prefix(),Message(role='user',content=planner_payload(payload))])
    plan,_=await ConversationService(None,Settings())._understand(item,command,payload,
        SimpleNamespace(execution=SimpleNamespace(execute=execute)),'fingerprint')
    if mode=='SOCIAL':assert plan.social_act=='ACK' and not plan.queries and len(calls)==2
    else:assert plan.operation=='EXPLAIN' and plan.document_indices==(3,) and len(calls)==3


def test_clarification_choices_remain_in_the_current_catalog_and_can_be_selected():
    text=scope_response('Information','ASK_CLARIFICATION',None,documents=DOCS[:2])
    assert 'Research registration' in text and 'Restaurant handbook' in text
    assert 'Membership rules' not in text and 'Autumn networking program' not in text
    assert explicit_document_choice(state('2',pending_question=text),DOCS[:2])==('restaurant',)
    assert explicit_document_choice(state('999',pending_question=text),DOCS[:2]) is None


@pytest.mark.parametrize('failure',[ErrorCode.TIMEOUT,ErrorCode.MODEL_NOT_CONFIGURED])
@pytest.mark.asyncio
async def test_provider_errors_are_not_disguised_as_ambiguity(failure):
    item=request();command=ExecutionRequest(tenant_id=item.tenant_id,capability='assistant.understanding',
        correlation_id='intent-tests',messages=[Message(role='user',content='Question')])
    with pytest.raises(ExecutionError) as error:
        await ConversationService(None,Settings())._understand(item,command,state(),SimpleNamespace(
            execution=SimpleNamespace(execute=AsyncMock(side_effect=ExecutionError(failure)))),'fingerprint')
    assert error.value.code==failure


@pytest.mark.asyncio
async def test_cancellation_is_not_converted_into_a_clarification():
    item=request();command=ExecutionRequest(tenant_id=item.tenant_id,capability='assistant.understanding',
        correlation_id='intent-tests',messages=[Message(role='user',content='Question')])
    with pytest.raises(asyncio.CancelledError):
        await ConversationService(None,Settings())._understand(item,command,state(),SimpleNamespace(
            execution=SimpleNamespace(execute=AsyncMock(side_effect=asyncio.CancelledError()))),'fingerprint')
