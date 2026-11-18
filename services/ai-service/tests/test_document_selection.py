from contextlib import asynccontextmanager
from types import SimpleNamespace
from unittest.mock import AsyncMock, patch
from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.core.errors import ErrorCode, ExecutionError
from app.features.advisory.schemas import AssistantRequest
from app.features.assistant.conversations import ConversationService
from app.features.execution.schemas import ExecutionResult
from app.core.config import Settings
from app.features.assistant.service import GroundedAssistantService
from app.features.entitlement.usage_policy import apply_configuration
from app.features.entitlement.usage_policy_schemas import DEFAULT_USAGE_CONFIGURATION


def service():
    settings=apply_configuration(Settings(AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE='ASSOCIATION_DOCUMENT'),DEFAULT_USAGE_CONFIGURATION)
    return GroundedAssistantService(SimpleNamespace(execution=SimpleNamespace(database=None)),settings)


def request(ids, **changes):
    return AssistantRequest(tenant_id=uuid4(),correlation_id='selection',retrieval_query='title',user_message='What is the title?',
        association_document_ids=ids,source_types=('ASSOCIATION_DOCUMENT',),**changes)


@pytest.mark.asyncio
async def test_selected_scope_only_narrows_the_company_allowlist():
    first,second=str(uuid4()),str(uuid4())
    with patch.object(ConversationService,'semantic_stateless',AsyncMock(return_value=ExecutionResult(None,'SUCCEEDED',None,None))) as run:
        await service()._answer(request((first,second),document_selection_ids=(first,)))
        assert run.await_args.args[0].association_document_ids==(first,)
        run.reset_mock()
        with pytest.raises(ExecutionError):await service()._answer(request((first,),document_selection_ids=(second,)))
        run.assert_not_awaited()


@pytest.mark.parametrize('ids',[(),('invalid',),(str(uuid4()),)*2,tuple(str(uuid4()) for _ in range(6))])
def test_invalid_or_empty_selection_never_means_all(ids):
    with pytest.raises(ValidationError):request((),document_selection_ids=ids)


@pytest.mark.asyncio
async def test_retry_with_another_selected_document_conflicts_even_if_authorized():
    first,second=str(uuid4()),str(uuid4());old=None
    class Session:
        async def scalar(self,statement):
            return old if 'ai_executions' in str(statement) else 0
    @asynccontextmanager
    async def sessions():yield Session()
    @asynccontextmanager
    async def serialized(*args):yield
    settings=SimpleNamespace(conversation_message_max_chars=4000,conversation_max_messages=20)
    conversation=ConversationService(SimpleNamespace(sessions=sessions),settings)
    conversation.serialized=serialized;conversation.owned=AsyncMock()
    conversation._semantic_turn=AsyncMock(return_value=ExecutionResult(None,'SUCCEEDED',None,None))
    item=request((first,second),document_selection_ids=(first,),conversation_id=uuid4(),external_actor_id='owner',idempotency_key='same-request')
    with patch('app.features.assistant.conversation_history_cache.load_history',AsyncMock(return_value=[])):
        await conversation.answer(item,'company',item.user_message,None)
        fingerprint=conversation._semantic_turn.await_args.args[6]
        old=SimpleNamespace(id=uuid4(),status='PENDING',request_fingerprint=fingerprint,provider_id=None,model_id=None,
            error_code=None,retrieved_chunk_count=None,resolution_kind='PROVIDER')
        assert (await conversation.answer(item,'company',item.user_message,None)).duplicate
        with pytest.raises(ExecutionError) as error:
            await conversation.answer(item.model_copy(update={'document_selection_ids':(second,)}),'company',item.user_message,None)
        assert error.value.code==ErrorCode.IDEMPOTENCY_CONFLICT
