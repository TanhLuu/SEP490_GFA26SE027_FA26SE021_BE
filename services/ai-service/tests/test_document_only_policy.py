"""Security boundaries for every document-chat entry point, independent of model wording."""
import json
from types import SimpleNamespace
from unittest.mock import AsyncMock, patch
from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.advisory.schemas import AssistantRequest
from app.features.integration.schemas import AssistantBody
from app.features.assistant.assistant_planner import parse_plan
from app.features.assistant.planner_contract import PLAN_SCHEMA, planner_prefix
from app.features.assistant.assistant_policy import DOCUMENT_PROMPT, document_history
from app.features.assistant.assistant_scope import scope_response
from app.features.assistant.service import GroundedAssistantService
from app.features.execution.schemas import ExecutionResult, Message
from app.features.execution.grounded_execution import GroundedExecutionService
from app.features.knowledge.schemas import ContextHit, GroundedExecutionRequest
from app.documents.models import ExtractedDocument, DocumentError
from app.documents.service import enforce_association_pages
from app.features.entitlement.usage_policy_schemas import DEFAULT_USAGE_CONFIGURATION
from app.features.entitlement.usage_policy import apply_configuration


def request(**changes):
    return AssistantRequest(tenant_id=uuid4(), correlation_id='document-policy',
        user_message='Which plan am I using?', retrieval_query='plan', **changes)


def service():
    settings = apply_configuration(Settings().model_copy(
        update={'association_document_source_type': 'ASSOCIATION_DOCUMENT'}), DEFAULT_USAGE_CONFIGURATION)
    return GroundedAssistantService(SimpleNamespace(execution=SimpleNamespace(database=None)), settings)


@pytest.mark.parametrize('source_types,documents', [
    (None, None), (None, ('doc',)), (('ASSOCIATION_DOCUMENT',), None),
    (('ASSOCIATION_PROFILE',), ('doc',)), (('COMPANY_PUBLIC_PROFILE',), ('doc',)),
    (('ASSOCIATION_DOCUMENT', 'ASSOCIATION_PROFILE'), ('doc',)),
])
@pytest.mark.asyncio
async def test_assistant_rejects_missing_allowlist_and_non_document_sources(source_types, documents):
    with patch('app.features.assistant.conversations.ConversationService.semantic_stateless') as run:
        with pytest.raises(ExecutionError) as error:
            await service()._answer(request(source_types=source_types, association_document_ids=documents))
        assert error.value.code == ErrorCode.ASSISTANT_INVALID_INPUT
        run.assert_not_called()


@pytest.mark.parametrize('conversation', [None, uuid4()])
@pytest.mark.asyncio
async def test_both_entry_points_use_document_pipeline_even_for_account_shaped_questions(conversation):
    item = request(source_types=('ASSOCIATION_DOCUMENT',), association_document_ids=(),
                   conversation_id=conversation, external_actor_id='owner')
    name = 'answer' if conversation else 'semantic_stateless'
    expected = ExecutionResult(uuid4(), 'SUCCEEDED', None, None, content='Document-only scope')
    with patch('app.features.assistant.conversations.ConversationService.' + name,
               AsyncMock(return_value=expected)) as run:
        assert await service()._answer(item, service_subject='company-membership-service') is expected
        assert run.await_args.args[0].association_document_ids == ()


@pytest.mark.parametrize('schema', [AssistantRequest, AssistantBody])
def test_retired_tool_cannot_be_supplied_through_either_contract(schema):
    data = dict(tenant_id=uuid4(), retrieval_query='documents', user_message='hello',
                owner_tool={'company_id': str(uuid4()), 'ticket': 'old-ticket'})
    if schema is AssistantRequest:
        data['correlation_id'] = 'policy-test'
    with pytest.raises(ValidationError):
        schema(**data)


def test_planner_has_no_business_tool_schema_or_examples():
    assert set(PLAN_SCHEMA['properties'])=={'query','subject','document_indices'}
    assert PLAN_SCHEMA['additionalProperties'] is False
    for reference in (False, True):
        for message in planner_prefix(reference):
            if message.role == 'assistant':
                assert set(json.loads(message.content))=={'query','subject','document_indices'}
    with pytest.raises(ExecutionError):
        parse_plan(json.dumps({'mode': 'READ_MY_ACCOUNT', 'field': 'PACKAGE'}))


def pair(kind, *, identity=None):
    identity = identity or uuid4()
    return [SimpleNamespace(role='ASSISTANT', execution_id=identity, turn_kind=kind),
            SimpleNamespace(role='USER', execution_id=identity)]


@pytest.mark.parametrize('old_kind', ['v9', 'dialogue-account-v5', 'dialogue-association-v1', ''])
def test_legacy_history_is_retained_but_cannot_enter_document_memory(old_kind):
    newest = pair('documents-dialogue-ack-v1')
    document = pair(DOCUMENT_PROMPT.version)
    old = pair(old_kind)
    rows = newest + document + old + pair(DOCUMENT_PROMPT.version)
    assert document_history(rows) == newest + document
    assert len(rows) == 8
    assert old[0].turn_kind == old_kind


@pytest.mark.parametrize('mode,act', [
    ('OUT_OF_SCOPE', None), ('ANSWER_DIRECTLY', 'HELP'),
    ('ANSWER_DIRECTLY', 'IDENTITY'), ('ANSWER_DIRECTLY', 'ACK'),
])
def test_non_factual_replies_need_no_database_or_service_lookup(mode, act):
    assert scope_response('Help me understand your scope', mode, act)
    assert scope_response('Bạn có thể giúp gì?', mode, act)


def test_document_limits_and_langchain_defaults():
    settings = Settings()
    assert settings.context_splitter == settings.chat_engine == 'langchain'
    assert settings.association_document_max_pages == 50
    assert settings.context_max_document_chars == 200000
    assert settings.document_upload_max_bytes == 10 * 1024 * 1024


@pytest.mark.parametrize('characters,accepted', [(150000,True),(150001,False)])
def test_association_upload_enforces_fifty_converted_pages(characters,accepted):
    document=ExtractedDocument('TXT','policy.txt','',characters,None)
    if accepted:
        assert enforce_association_pages(document,Settings()).page_count==50
    else:
        with pytest.raises(DocumentError):
            enforce_association_pages(document,Settings())


@pytest.mark.asyncio
async def test_citation_retains_the_end_of_the_actual_evidence_chunk():
    content = 'Nội dung đầu đoạn. ' * 45 + 'Phí trong quy chế là 450.000 đồng.'
    hit = ContextHit(uuid4(), uuid4(), uuid4(), 'ASSOCIATION_DOCUMENT', 'tenant',
                     'allowed', '7', 'Quy chế', 0, content, 'a' * 64, 1.)
    settings = service().settings
    grounded = GroundedExecutionService(None, None, settings)
    command = GroundedExecutionRequest(tenant_id=uuid4(), capability='assistant.grounded',
        correlation_id='citation-test', retrieval_query='Phí theo quy chế?',
        messages=(Message(role='user', content='Phí theo quy chế?'),),
        source_types=('ASSOCIATION_DOCUMENT',), association_document_ids=('allowed',))
    _, evidence = await grounded.prepare(command, prompt=DOCUMENT_PROMPT, evidence_hits=(hit,))
    assert evidence.citations[0].excerpt == content
    assert evidence.citations[0].external_document_id == 'allowed'
    assert evidence.citations[0].source_version == '7'
