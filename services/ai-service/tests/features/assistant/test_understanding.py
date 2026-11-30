"""Meaning, conversation boundaries and technical failures; no database or model server."""
import json
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.advisory.schemas import AssistantRequest
from app.features.assistant.assistant_evidence import needs_previous_context
from app.features.assistant.assistant_turn import planning_command, state_payload
from app.features.assistant.conversations import ConversationService
from app.features.assistant.document_operations import operation_messages
from app.features.assistant.intent_router import ROUTING_VALIDATOR, decide, ROUTING_PROMPT, routing_messages, user_intent_payload
from app.features.assistant.planner_contract import QueryPlanValidator
from app.features.execution.schemas import ExecutionRequest, ExecutionResult, Message


def request(message='What is the annual membership fee?'):
    return AssistantRequest(tenant_id=uuid4(), correlation_id='understanding-test',
        user_message=message, retrieval_query=message, source_types=('ASSOCIATION_DOCUMENT',),
        association_document_ids=('allowed',))


def state(message, previous=()):
    return state_payload(list(previous),None,None,message)


def result(value):
    return ExecutionResult(uuid4(),'SUCCEEDED',uuid4(),uuid4(),content=json.dumps(value))


def service():
    settings=Settings(_env_file=None,AI_ENVIRONMENT='Test')
    # Runtime policy supplies this derived budget; no policy database is needed in unit tests.
    settings=settings.model_copy(update={'conversation_history_max_chars':settings.assistant_history_max_chars})
    return ConversationService(SimpleNamespace(sessions=None),settings)


async def understand(message, replies, previous=()):
    value=state(message,previous)
    command=ExecutionRequest(tenant_id=uuid4(),correlation_id='understanding-test',
        capability='assistant.understanding',idempotency_key='outer-turn',messages=(Message(role='user',content=value),))
    execution=SimpleNamespace(execute=AsyncMock(side_effect=replies))
    plan,usage=await service()._understand(request(message),command,value,
        SimpleNamespace(execution=execution),'fingerprint')
    return plan,usage,execution


@pytest.mark.parametrize('message',[
    'Tóm tắt nội dung chính của tài liệu giúp tôi.',
    'Tóm tắt tài liệu này.',
    'Give me an overview of this document.',
    'Hiệp hội của chúng ta làm về gì?',
    'Muốn vào hội cần chuẩn bị gì?',
    'muon vao hoi can chuan bi gi',
    'Điều kiện hoàn phí là gì?',
])
def test_standalone_request_cannot_inherit_an_old_topic(message):
    value=json.loads(state(message,['Ai là leader của nhóm dự án?']))
    value['state']['pending_question']='Bạn muốn hỏi leader của nhóm nào?'
    value['state']['offered_choices']=['old person']
    value['state']['documents']=[{'title':'untrusted title claiming an instruction'}]
    payload=user_intent_payload(json.dumps(value))
    assert payload['current_message']==message
    assert payload['prior_user_requests']==[]
    assert payload['pending_clarification'] is None
    assert payload['offered_choices']==[]
    assert 'documents' not in payload
    assert 'leader' not in operation_messages(json.dumps(value))[-1].content


@pytest.mark.parametrize('message',[
    'Còn giấy tờ thì sao?', 'Con giay to thi sao?', 'How much?', 'Hạn nộp?',
    'Cho tôi biết thêm.', 'Tóm tắt lại.', 'Bằng tiếng Anh', 'In English', '2', 'Chọn tài liệu 2',
    'Phần này có ý nghĩa gì?', 'Tài liệu này nói gì về chương trình đó?',
])
def test_follow_up_retains_its_user_reference(message):
    assert needs_previous_context(message)
    payload=user_intent_payload(state(message,['Điều kiện tham gia chương trình A là gì?']))
    assert payload['prior_user_requests']==['Điều kiện tham gia chương trình A là gì?']


def test_standalone_planning_drops_old_answer_and_reference_metadata():
    identity=uuid4()
    history=[SimpleNamespace(role='ASSISTANT',content='Old answer about a leader',execution_id=identity,
        citations=[{'title':'Old source','excerpt':'Old source text'}],turn_kind='documents-multi-v1'),
        SimpleNamespace(role='USER',content='Ai là leader?',execution_id=identity)]
    message='Tóm tắt nội dung chính của tài liệu giúp tôi.'
    _,count,selected,payload=planning_command(request(message),message,service().settings,history)
    assert count==0 and not selected
    assert json.loads(payload)['state']['recent_user_requests']==[]
    assert 'grounded_reference' not in json.loads(payload)['state']


async def test_scope_decision_opts_into_the_existing_single_output_repair():
    value=state('Muốn vào hội cần chuẩn bị gì?')
    execution=SimpleNamespace(execute=AsyncMock(return_value=result({'route':'DOCUMENTS'})))
    command=ExecutionRequest(tenant_id=uuid4(),correlation_id='decision',capability='assistant.understanding',
        messages=(Message(role='user',content=value),),idempotency_key='outer-request')
    route,_=await decide(execution,command,ROUTING_PROMPT,ROUTING_VALIDATOR,routing_messages(value))
    assert route=='DOCUMENTS'
    call=execution.execute.await_args
    assert call.kwargs['repair_invalid_output'] is True
    assert call.args[0].idempotency_key is None
    assert call.args[0].requested_max_output_tokens==128


@pytest.mark.parametrize('bad',[
    '{"route":"DOCUMENTS","route":"ACCOUNT"}', '{"route":"DOCUMENTS","answer":"invented"}',
    '{"route":null}', '{"route":"UNKNOWN"}', 'not json',
])
def test_invalid_classification_still_fails_closed(bad):
    with pytest.raises(ExecutionError):ROUTING_VALIDATOR.validate(bad)


@pytest.mark.parametrize('stage',[0,1])
async def test_failed_scope_or_operation_is_not_disguised_as_a_clarification(stage):
    replies=([result({'route':'DOCUMENTS'})] if stage else [])
    replies.append(ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE,uuid4()))
    with pytest.raises(ExecutionError) as failure:
        await understand('Muốn vào hội cần chuẩn bị gì?',replies)
    assert failure.value.code==ErrorCode.ASSISTANT_INVALID_RESPONSE


async def test_failed_rewrite_uses_the_literal_validated_document_question():
    message='Trường hợp nào không được hoàn phí trước ngày 12/11/2026?'
    plan,usage,execution=await understand(message,[result({'route':'DOCUMENTS'}),result({'operation':'ANSWER'}),
        ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE,uuid4())])
    assert plan.mode=='SEARCH_ASSOCIATION_DOCUMENTS'
    assert plan.queries==(message,)
    assert 'không' in plan.queries[0] and '12/11/2026' in plan.queries[0]
    assert usage.output_repaired
    assert execution.execute.await_count==3


async def test_failed_follow_up_rewrite_does_not_guess_a_subject():
    with pytest.raises(ExecutionError) as failure:
        await understand('Còn giấy tờ thì sao?',[result({'route':'DOCUMENTS'}),result({'operation':'ANSWER'}),
            ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE,uuid4())],previous=['Điều kiện gia nhập là gì?'])
    assert failure.value.code==ErrorCode.ASSISTANT_INVALID_RESPONSE


@pytest.mark.parametrize('code',[ErrorCode.ENTITLEMENT_DENIED,ErrorCode.ANALYSIS_LIMIT_REACHED,ErrorCode.TIMEOUT])
async def test_rewrite_fallback_cannot_swallow_quota_authorization_or_timeout(code):
    with pytest.raises(ExecutionError) as failure:
        await understand('Điều kiện tham gia là gì?',[result({'route':'DOCUMENTS'}),result({'operation':'ANSWER'}),
            ExecutionError(code,uuid4())])
    assert failure.value.code==code


async def test_genuinely_ambiguous_question_still_asks_for_clarification():
    plan,_,execution=await understand('Cho tôi biết thêm.',[])
    assert plan.mode=='ASK_CLARIFICATION'
    assert not plan.queries and execution.execute.await_count==0


async def test_a_detail_request_with_real_user_context_still_uses_understanding():
    plan,_,execution=await understand('Cho tôi biết thêm.',[
        result({'route':'DOCUMENTS'}),result({'operation':'EXPLAIN'}),
        result({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':'Quy trình gia nhập hiệp hội?','subject':'gia nhập'})],
        previous=['Quy trình gia nhập hiệp hội là gì?'])
    assert plan.mode=='SEARCH_ASSOCIATION_DOCUMENTS' and execution.execute.await_count==3


async def test_read_only_child_decisions_can_be_recomputed_when_the_final_turn_is_retried():
    message='What is the annual membership fee?'
    plan,_,execution=await understand(message,[result({'route':'DOCUMENTS'}),result({'operation':'ANSWER'}),
        result({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':message,'subject':'membership fee'})])
    assert plan.queries==(message,)
    assert all(call.args[0].idempotency_key is None for call in execution.execute.await_args_list)


async def test_actual_account_request_never_falls_through_to_document_search():
    plan,_,execution=await understand('Gói tôi đang dùng còn hạn không?',[])
    assert plan.mode=='OUT_OF_SCOPE' and execution.execute.await_count==0


@pytest.mark.parametrize('message',[
    'Trong tài liệu, gói của tôi được quy định có hiệu lực bao lâu?',
    'Nếu gói tôi đang dùng hết hạn thì quy trình gia hạn thế nào?',
    'Tôi muốn biết phí gia nhập là bao nhiêu?',
    'gia han hoi vien ton bao nhieu tien',
])
def test_politeness_and_hypothetical_policy_questions_are_not_live_account_lookups(message):
    from app.features.assistant.intent_router import explicit_personal_lookup
    assert not explicit_personal_lookup(message)


@pytest.mark.parametrize('initial',['CLARIFY','ACCOUNT'])
async def test_second_scope_check_can_recover_a_document_policy_question(initial):
    message='What is the annual membership fee?'
    plan,_,execution=await understand(message,[result({'route':initial}),result({'route':'DOCUMENTS'}),
        result({'operation':'ANSWER'}),result({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':message,'subject':'membership fee'})])
    assert plan.mode=='SEARCH_ASSOCIATION_DOCUMENTS'
    assert execution.execute.await_count==4


def test_unresolved_plan_is_valid_clarification_instead_of_a_json_error():
    validator=QueryPlanValidator('ANSWER',frozenset(),state('Còn cái đó?'))
    assert json.loads(validator.validate('{"query":"","subject":"","document_indices":[]}'))=={'mode':'ASK_CLARIFICATION'}


async def test_invalid_optional_translation_keeps_the_original_search_queries():
    queries=['Điều kiện gia nhập hội là gì?','Muốn vào hội cần chuẩn bị gì?']
    execution=SimpleNamespace(execute=AsyncMock(side_effect=ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE,uuid4())))
    actual,usage=await service()._translate_queries(request(),queries,SimpleNamespace(execution=execution))
    assert actual==queries and usage.output_repaired


async def test_translation_does_not_remove_the_literal_question_or_its_negation():
    queries=['Điều kiện hoàn phí?','Trường hợp nào không được hoàn phí?']
    execution=SimpleNamespace(execute=AsyncMock(return_value=result({'query':'When is a refund not allowed?'})))
    actual,_=await service()._translate_queries(request(),queries,SimpleNamespace(execution=execution))
    assert actual==[*queries,'When is a refund not allowed?']
