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


@pytest.mark.parametrize('internal_evidence', [False, True])
async def test_final_prompt_and_citations_share_explicit_evidence_cap(internal_evidence):
    tenant = uuid4()
    hits = tuple(ContextHit(uuid4(), uuid4(), uuid4(), 'ASSOCIATION_DOCUMENT', str(tenant), str(uuid4()),
        '1', f'Title {i}', i, f'approved-content-{i}', 'a'*64, 1.) for i in range(8))
    class Retriever:
        async def retrieve(self, request): return hits
    grounded = GroundedExecutionService(Retriever(), object(), Settings(_env_file=None))
    request = GroundedExecutionRequest(tenant_id=tenant, capability='assistant.grounded', correlation_id='cap',
        retrieval_query='question', top_k=5, messages=(Message(role='user', content='question'),))
    augmented, grounding = await grounded.prepare(request, prompt=PROMPTS['assistant.grounded.v7'],
        **({'evidence_hits': hits} if internal_evidence else {}))
    assert grounding.retrieved_chunk_count == len(grounding.citations) == 5
    assert grounding.evidence_passages == hits[:5]
    text = '\n'.join(m.content for m in augmented.messages)
    assert 'approved-content-4' in text and 'approved-content-5' not in text

async def test_empty_retrieval_uses_owning_database_policy_without_provider(monkeypatch):
    from usage_policy_helpers import deployment_policy
    monkeypatch.setattr('app.services.usage_policy.effective_settings', deployment_policy)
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


def _purge_harness(stored):
    """Fake session for one association source; `stored` holds (id, version) rows of the purged document."""
    from contextlib import asynccontextmanager
    from types import SimpleNamespace
    from app.services.context_ingestion import ContextIngestionService
    settings = Settings(_env_file=None, AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE='ASSOCIATION_DOCUMENT')
    source, executed, added = SimpleNamespace(id=uuid4(), updated_at=None), [], []
    class Session:
        async def scalar(self, statement):
            return source
        async def execute(self, statement):
            sql = str(statement.compile(dialect=postgresql.dialect()))
            executed.append(sql)
            if sql.startswith('SELECT'):
                assert 'external_document_id' in sql and 'source_id' in sql
                return SimpleNamespace(all=lambda: [SimpleNamespace(id=i, source_version=v) for i, v in stored])
        def add(self, row):
            added.append(row)
    class Sessions:
        @asynccontextmanager
        async def begin(self):
            yield Session()
    return ContextIngestionService(SimpleNamespace(sessions=Sessions()), settings), source, executed, added


async def test_purge_removes_every_version_leaves_a_tombstone_and_clears_cached_answers():
    from app.services.assistant_cache import AssistantAnswerCache
    from app.services.context_ingestion import PURGED_VERSION
    stored = [(uuid4(), '1'), (uuid4(), '2')]
    service, source, executed, added = _purge_harness(stored)
    AssistantAnswerCache._entries['stale'] = (0, None)
    assert await service.purge_document(uuid4(), 'ASSOCIATION_DOCUMENT', 'tenant', 'doc') == 2
    deletes = [sql for sql in executed if sql.startswith('DELETE')]
    # Chunks/vectors, document rows and tenant answer cache are removed.
    assert deletes[0].startswith('DELETE FROM ai_context_chunks') and deletes[1].startswith('DELETE FROM ai_context_documents')
    assert len(deletes) == 3 and source.updated_at is not None and not AssistantAnswerCache._entries
    tombstone = added[0]
    assert (tombstone.source_version, tombstone.is_active, tombstone.title) == (PURGED_VERSION, False, None)
    # Purging again keeps the single tombstone and still clears derived answer cache.
    service, _, executed, added = _purge_harness([(tombstone.id, PURGED_VERSION)])
    assert await service.purge_document(uuid4(), 'ASSOCIATION_DOCUMENT', 'tenant', 'doc') == 0
    assert [sql for sql in executed if sql.startswith('DELETE')] == ['DELETE FROM ai_shared_answers WHERE ai_shared_answers.tenant_id = %(tenant_id_1)s::UUID'] and added == []
    with pytest.raises(ExecutionError):
        await service.purge_document(uuid4(), 'COMPANY_PUBLIC_PROFILE', 'tenant', 'doc')


async def test_an_upload_arriving_after_deletion_cannot_write_the_document_back():
    from types import SimpleNamespace
    from app.schemas.context import ContextIngestionRequest
    from app.services.context_ingestion import ContextIngestionService, PURGED_VERSION
    settings = Settings(_env_file=None, AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE='ASSOCIATION_DOCUMENT')
    source, added = SimpleNamespace(id=uuid4(), updated_at=None), []
    class Session:
        def __init__(self):
            self.lookups = iter([source, None])  # the locked source, then no row for this exact version
        async def execute(self, statement):
            return None
        async def scalar(self, statement):
            return next(self.lookups)
        async def scalars(self, statement):
            return SimpleNamespace(all=lambda: ['3', PURGED_VERSION])
        def add(self, row):
            added.append(row)
    request = ContextIngestionRequest(tenant_id=uuid4(), source_type='ASSOCIATION_DOCUMENT', external_source_id='tenant',
        external_document_id='doc', source_version='4', title='Quy chế', content='Nội dung tài liệu cũ.')
    with pytest.raises(ExecutionError) as error:
        await ContextIngestionService(SimpleNamespace(sessions=None), settings).ingest_in_session(Session(), request)
    assert error.value.code == ErrorCode.CONTEXT_VERSION_CONFLICT and added == []


async def test_purge_endpoint_rejects_other_callers_and_other_tenants(tmp_path):
    tenant=uuid4(); keys=ServiceTokens(tmp_path/'public.pem',subject='company-membership-service')
    settings=keys.settings(AI_CONTEXT_WRITER_SERVICE_SUBJECTS=keys.subject, AI_COMPANY_CONTEXT_KEY_ID=keys.kid)
    app=create_app(settings)
    async with app.router.lifespan_context(app):
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app),base_url='http://test') as client:
            headers={'Authorization':'Bearer '+keys.token(changes={'tenant_id':str(tenant)}),'X-Correlation-Id':'test'}
            body={'tenant_id':str(uuid4()),'source_type':'DOCUMENT','external_source_id':'tenant','external_document_id':'doc'}
            response=await client.post('/internal/ai/context/documents/purge',headers=headers,json=body)
            assert response.status_code==403 and response.json()['code']=='AI_AUTH_CALLER_FORBIDDEN'
            headers['Authorization']='Bearer '+keys.token(changes={'sub':'untrusted','service':'untrusted','tenant_id':str(tenant)})
            assert (await client.post('/internal/ai/context/documents/purge',headers=headers,json=body)).status_code==403


async def test_retention_cleanup_keeps_tombstones_so_old_uploads_stay_refused():
    from contextlib import asynccontextmanager
    from datetime import timedelta
    from types import SimpleNamespace
    from app.db.base import utc_now
    from app.schemas.context import ContextIngestionRequest
    from app.services.context_ingestion import ContextIngestionService, PURGED_VERSION
    from app.services.maintenance import ProjectionMaintenance
    old = utc_now() - timedelta(days=400)
    # One deleted document (only its tombstone remains) and an outdated version of another document,
    # both inactive and far past retention.
    rows = [SimpleNamespace(id=uuid4(), document='deleted', source_version=PURGED_VERSION, is_active=False, updated_at=old),
            SimpleNamespace(id=uuid4(), document='kept', source_version='1', is_active=False, updated_at=old)]
    selections = []
    class CleanupSession:
        async def scalars(self, statement):
            compiled = statement.compile(dialect=postgresql.dialect())
            if 'FROM ai_context_documents' not in str(compiled):
                return SimpleNamespace(all=lambda: [])
            selections.append(str(compiled))
            # Rows are all inactive and old; the only remaining condition is the tombstone exclusion.
            excluded = 'ai_context_documents.source_version !=' in str(compiled) and PURGED_VERSION in compiled.params.values()
            return SimpleNamespace(all=lambda: [row.id for row in rows if not (excluded and row.source_version == PURGED_VERSION)])
        async def execute(self, statement):
            compiled = statement.compile(dialect=postgresql.dialect())
            ids = next((value for value in compiled.params.values() if isinstance(value, list)), [])
            if str(compiled).startswith('DELETE FROM ai_context_documents'):
                rows[:] = [row for row in rows if row.id not in ids]
            return SimpleNamespace(rowcount=len(ids))
    class Sessions:
        @asynccontextmanager
        async def begin(self):
            yield CleanupSession()
    settings = Settings(_env_file=None, AI_MAINTENANCE_ENABLED=True, AI_PROJECTION_PURGE_AFTER_DAYS=30,
                        AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE='ASSOCIATION_DOCUMENT')
    counts = await ProjectionMaintenance(SimpleNamespace(sessions=Sessions()), settings).purge_obsolete()
    assert counts.context_documents_deleted == 1 and len(selections) == 1
    assert [row.source_version for row in rows] == [PURGED_VERSION]
    # After the cleanup, an upload that was still running when the document was deleted is still refused.
    source = SimpleNamespace(id=uuid4(), updated_at=None)
    class IngestSession:
        def __init__(self):
            self.lookups = iter([source, None])
        async def execute(self, statement):
            return None
        async def scalar(self, statement):
            return next(self.lookups)
        async def scalars(self, statement):
            return SimpleNamespace(all=lambda: [row.source_version for row in rows if row.document == 'deleted'])
        def add(self, row):
            raise AssertionError('a deleted document must not be written back')
    request = ContextIngestionRequest(tenant_id=uuid4(), source_type='ASSOCIATION_DOCUMENT', external_source_id='tenant',
        external_document_id='deleted', source_version='7', title='Quy chế', content='Nội dung cũ.')
    with pytest.raises(ExecutionError) as error:
        await ContextIngestionService(SimpleNamespace(sessions=None), settings).ingest_in_session(IngestSession(), request)
    assert error.value.code == ErrorCode.CONTEXT_VERSION_CONFLICT
