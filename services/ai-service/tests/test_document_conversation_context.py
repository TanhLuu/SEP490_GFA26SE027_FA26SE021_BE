import json
from types import SimpleNamespace
from unittest.mock import AsyncMock, patch
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ExecutionError
from app.features.advisory.schemas import AssistantRequest
from app.features.assistant.assistant_language import generation_question
from app.features.assistant.assistant_planner import PlanValidator, TurnPlan, parse_plan, planner_payload
from app.features.assistant.assistant_policy import DOCUMENT_PROMPT
from app.features.assistant.assistant_turn import planning_command
from app.features.assistant.conversations import ConversationService
from app.features.entitlement.usage_policy import apply_configuration
from app.features.entitlement.usage_policy_schemas import DEFAULT_USAGE_CONFIGURATION
from app.features.execution.schemas import ExecutionResult


def settings():
    return apply_configuration(Settings(), DEFAULT_USAGE_CONFIGURATION).model_copy(update={
        'assistant_history_max_chars': 12000, 'conversation_history_max_chars': 12000,
        'conversation_input_max_chars': 30000})


def history_pair(question, document='current'):
    identity = uuid4()
    citations = [dict(title='Research reference', excerpt='Research reference\nProject name from source.',
                      external_document_id=document)] if document else []
    return [SimpleNamespace(role='ASSISTANT', execution_id=identity,
        content='A bounded answer about the research reference document from the cited source.',
        citations=citations, turn_kind=DOCUMENT_PROMPT.version if document else 'dialogue-account-v4'),
        SimpleNamespace(role='USER', execution_id=identity, content=question)]


def request(message):
    return AssistantRequest(tenant_id=uuid4(), correlation_id='context-regression',
        user_message=message, retrieval_query=message, association_document_ids=('current',),
        source_types=('ASSOCIATION_DOCUMENT',))


def test_planner_sees_source_and_previous_user_request_without_trusting_old_generated_prose():
    state=json.dumps({'current_message':'Tiếng Việt là gì?', 'state':{
        'recent_user_requests':['Tên đề tài tiếng Anh là gì?'], 'topic_hint':None,'pending_question':None,
        'grounded_reference':{'document_title':'Research document','cited_text':'Verified source quote.',
                              'reply':'An old generated claim'}}})
    payload=planner_payload(state)
    assert 'Tên đề tài tiếng Anh là gì?' in payload
    assert 'Verified source quote.' in payload
    assert 'An old generated claim' not in payload


@pytest.mark.parametrize('different_document',[False,True])
def test_document_context_stops_at_legacy_account_or_other_document(different_document):
    history=(history_pair('Tên tiếng Anh là gì?') + history_pair('Tóm tắt tài liệu') +
             history_pair('Thời hạn đến khi nào?', 'older' if different_document else None))
    item=request('Tiếng Việt')
    _,_,_,state=planning_command(item,item.user_message,settings(),history)
    assert json.loads(state)['state']['recent_user_requests']==['Tóm tắt tài liệu','Tên tiếng Anh là gì?']
    assert 'Thời hạn' not in planner_payload(state)
    assert 'Thời hạn' not in generation_question(item.user_message,'Tên tiếng Việt của dự án là gì?',state)


@pytest.mark.parametrize('operation',['ANSWER','SUMMARIZE_DOCUMENT','EXPLAIN'])
def test_document_plan_preserves_current_operation_with_a_sourced_subject(operation):
    subject='Báo cáo dự án Nghiên cứu mùa xuân'
    state=json.dumps({'current_message':'Tiếng Việt', 'state':{'recent_user_requests':[],
        'grounded_reference':{'reply':subject,'cited_text':subject}}})
    value=json.dumps(dict(mode='SEARCH_ASSOCIATION_DOCUMENTS',query=subject+' tiếng Việt',
        subject=subject,operation=operation))
    assert parse_plan(PlanValidator(frozenset(),state).validate(value)).operation==operation


def test_document_plan_rejects_an_unknown_operation():
    with pytest.raises(ExecutionError):
        parse_plan(json.dumps(dict(mode='SEARCH_ASSOCIATION_DOCUMENTS',query='report',
            subject='report',operation='EXECUTE_TOOL')))


@pytest.mark.parametrize('mode,act',[('ANSWER_DIRECTLY','ACK'),('OUT_OF_SCOPE',None)])
@pytest.mark.asyncio
async def test_latest_speech_act_cannot_be_overwritten_by_a_second_context_planner(mode,act):
    item=request('A correction or a different request')
    runtime=settings()
    service=ConversationService(None,runtime)
    usage=ExecutionResult(uuid4(),'SUCCEEDED',None,None)
    service._understand=AsyncMock(return_value=(TurnPlan(mode,social_act=act),usage))
    service.reuse=AsyncMock(return_value=usage)
    execution=SimpleNamespace(execute=AsyncMock())
    grounded=SimpleNamespace(execution=execution)
    async def catalog(_grounded,_request,command,state):
        return command,state
    with patch('app.features.assistant.conversations.planning_documents',side_effect=catalog):
        result=await service._semantic_run(item,'company',item.user_message,grounded,None,
            DOCUMENT_PROMPT,'fingerprint',2,history_pair('An earlier document question'),None,None)
    assert service._understand.await_count==1
    execution.execute.assert_not_awaited()
    assert result.citations==() and result.retrieved_chunk_count==0
