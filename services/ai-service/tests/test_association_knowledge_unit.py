from contextlib import asynccontextmanager
from types import SimpleNamespace
from uuid import uuid4
import pytest
from sqlalchemy.dialects import postgresql
from app.core.config import Settings
from app.schemas.context import ContextHit, GroundedExecutionRequest, RetrievalRequest
from app.schemas.advisory import AssistantRequest
from app.schemas.execution import ExecutionResult, Message
from app.services.errors import ErrorCode, ExecutionError
from app.services.grounded_execution import GroundedExecutionService
from app.services.grounded_assistant import GroundedAssistantService
from app.services.postgres_context_retriever import PostgresContextRetriever
from app.services.output_validation import PlainTextOutputValidator, GroundedOutputValidator
from app.prompts.registry import PROMPTS
from app.main import create_app
from service_tokens import ServiceTokens
import httpx

async def test_citations_are_from_selected_evidence_and_excerpt_uses_config():
    tenant=uuid4(); document=uuid4()
    hit=ContextHit(uuid4(), uuid4(), uuid4(), 'DYNAMIC_DOCUMENT', str(tenant), str(document), '2',
        'Title from approved projection', 0, 'Approved evidence, not invented', 'a'*64, .75)
    class Retriever:
        async def retrieve(self, request):
            assert request.tenant_id == tenant and request.association_document_ids == (str(document),)
            return (hit,)
    class Execution:
        async def execute(self, request, **kwargs):
            assert 'Approved evidence' in request.messages[1].content
            return ExecutionResult(uuid4(), 'SUCCEEDED', None, None, content='Answer [1]')
    settings=Settings(_env_file=None, AI_RAG_CITATION_EXCERPT_CHARS=8)
    grounded=GroundedExecutionService(Retriever(),Execution(),settings)
    request=GroundedExecutionRequest(tenant_id=tenant, capability='assistant.grounded', correlation_id='test',
        retrieval_query='question', association_document_ids=(str(document),), messages=(Message(role='user',content='question'),))
    answer=await grounded.execute(request, prompt=PROMPTS['assistant.grounded.v3'], validator=PlainTextOutputValidator(100,ErrorCode.ASSISTANT_INVALID_RESPONSE))
    assert answer.citations[0].external_document_id == str(document)
    assert answer.citations[0].excerpt == hit.content[:8] and answer.citations[0].source_version == '2'

async def test_empty_retrieval_uses_owning_database_policy_without_provider(monkeypatch):
    tenant=uuid4(); called=[]
    class Retriever:
        async def retrieve(self, request): return ()
    @asynccontextmanager
    async def sessions(): yield object()
    async def entitled(session, requested): assert requested == tenant; called.append(requested)
    monkeypatch.setattr('app.services.grounded_assistant.require_entitlement', entitled)
    execution=SimpleNamespace(database=SimpleNamespace(sessions=sessions))
    settings=Settings(_env_file=None)
    assistant=GroundedAssistantService(GroundedExecutionService(Retriever(),execution,settings),settings)
    result=await assistant.answer(AssistantRequest(tenant_id=tenant, correlation_id='test', retrieval_query='question',
        user_message='question', no_evidence_message='Approved policy from Company database'))
    assert result.no_evidence and result.execution_id is None and result.citations == ()
    assert result.content == 'Approved policy from Company database' and called == [tenant]


def test_document_allowlist_and_tenant_are_bound_in_retrieval_sql():
    tenant=uuid4(); document=str(uuid4())
    settings=Settings(_env_file=None, AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE='DYNAMIC_DOCUMENT')
    statement=PostgresContextRetriever(None,settings).statement(RetrievalRequest(tenant_id=tenant, query='q',
        association_document_ids=(document,)))
    compiled=statement.compile(dialect=postgresql.dialect())
    assert 'tenant_id =' in str(compiled) and 'external_document_id IN' in str(compiled)
    assert tenant in compiled.params.values() and [document] in compiled.params.values()


def test_model_cannot_reference_a_fabricated_citation_number():
    validator=GroundedOutputValidator(PlainTextOutputValidator(200,ErrorCode.ASSISTANT_INVALID_RESPONSE),2)
    assert validator.validate('Answer [2]') == 'Answer [2]'
    with pytest.raises(ExecutionError): validator.validate('Invented evidence [3]')

async def test_context_writer_rejects_wrong_subject_and_cross_tenant(tmp_path):
    tenant=uuid4(); keys=ServiceTokens(tmp_path/'public.pem',subject='company-membership-service')
    settings=keys.settings(AI_CONTEXT_WRITER_SERVICE_SUBJECTS=keys.subject, AI_COMPANY_CONTEXT_KEY_ID=keys.kid)
    app=create_app(settings)
    async with app.router.lifespan_context(app):
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app),base_url='http://test') as client:
            headers={'Authorization':'Bearer '+keys.token(changes={'tenant_id':str(tenant)}),'X-Correlation-Id':'test'}
            response=await client.post('/internal/ai/context/documents/activation',headers=headers,json={
                'tenant_id':str(uuid4()),'source_type':'DOCUMENT','external_source_id':'tenant',
                'external_document_id':'doc','source_version':'1','is_active':False})
            assert response.status_code==403 and response.json()['code']=='AI_AUTH_CALLER_FORBIDDEN'
            headers['Authorization']='Bearer '+keys.token(changes={'sub':'untrusted','service':'untrusted','tenant_id':str(tenant)})
            assert (await client.post('/internal/ai/context/documents/activation',headers=headers,json={})).status_code==403


def test_legacy_callers_without_company_allowlist_cannot_retrieve_uploaded_documents():
    settings=Settings(_env_file=None, AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE='CONFIGURED_DOCUMENT')
    statement=PostgresContextRetriever(None,settings).statement(RetrievalRequest(tenant_id=uuid4(),query='q'))
    compiled=statement.compile(dialect=postgresql.dialect())
    assert 'source_type !=' in str(compiled) and 'external_document_id IN' in str(compiled)
    assert 'CONFIGURED_DOCUMENT' in compiled.params.values() and [] in compiled.params.values()
