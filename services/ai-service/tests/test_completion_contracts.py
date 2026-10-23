"""AI completion checks: fakes/SQL compilation only; no database or provider network."""
import json
from contextlib import asynccontextmanager
from dataclasses import replace
from types import SimpleNamespace
from uuid import uuid4
import httpx
import pytest
from sqlalchemy.dialects import postgresql
from usage_policy_helpers import PolicySettings as Settings
from app.providers.openai_compatible import OpenAiCompatibleTransport
from app.schemas.context import ContextHit, RetrievalRequest
from app.schemas.execution import ExecutionResult, Message
from app.schemas.matching import MatchRequest
from app.services.embeddings import EmbeddingService, cosine
from app.services.errors import ErrorCode, ExecutionError
from app.services.hybrid_context_retriever import HybridContextRetriever
from app.services.matching_service import MatchingService
from app.services.matching_validation import prepare_match
from app.services.model_selector import ModelSelector, SelectedModel
from app.services.postgres_context_retriever import PostgresContextRetriever
from app.services.provider_connection import ProviderConnectionTester
SETTINGS = Settings(_env_file=None, AI_ENVIRONMENT='Test')

async def test_discovery_returns_only_bounded_model_identifiers():
    calls = []

    def upstream(request):
        calls.append(request)
        return httpx.Response(200, json={'data': [{'id': 'qwen'}, {'id': 'embed'}, {'id': 'qwen'}, {'id': 'bad\nname'}, {'id': 'x' * 257}], 'secret': 'not-public'})
    result = await ProviderConnectionTester(SETTINGS, transport=httpx.MockTransport(upstream)).test({'code': 'local', 'base_url': 'http://localhost:11434', 'provider_kind': 'LOCAL'}, discovery=True)
    assert result['models'] == ['embed', 'qwen'] and 'not-public' not in str(result)
    assert len(calls) == 1 and calls[0].method == 'GET' and (calls[0].url.path == '/v1/models')

async def test_embeddings_use_batch_endpoint_and_preserve_order():
    calls = []

    def upstream(request):
        calls.append(request)
        return httpx.Response(200, json={'data': [{'index': 1, 'embedding': [0, 1]}, {'index': 0, 'embedding': [1, 0]}]})
    selection = SelectedModel(uuid4(), uuid4(), 'embed', 'http://localhost:11434/v1', None, model_kind='EMBEDDING')
    result = await OpenAiCompatibleTransport(SETTINGS, http_transport=httpx.MockTransport(upstream)).complete(selection, (Message(role='user', content='first'), Message(role='user', content='second')))
    assert json.loads(result.content) == [[1, 0], [0, 1]]
    body = json.loads(calls[0].content)
    assert calls[0].url.path == '/v1/embeddings' and body['input'] == ['first', 'second']
    assert not {'messages', 'max_tokens', 'response_format'} & body.keys()

def test_malformed_embeddings_fail_closed():
    invalid_batches = [[], [{'index': 0, 'embedding': [0, 0]}], [{'index': True, 'embedding': [1]}], [{'index': 0, 'embedding': [float('nan')]}], [{'index': 0, 'embedding': [True]}], [{'index': 0, 'embedding': [1]}, {'index': 0, 'embedding': [1]}], [{'index': 0, 'embedding': [1]}, {'index': 1, 'embedding': [1, 0]}]]
    for index, rows in enumerate(invalid_batches):
        with pytest.raises(ExecutionError) as error:
            OpenAiCompatibleTransport.parse_embeddings(json.dumps({'data': rows}).encode(), max(1, len(rows)))
        assert error.value.code == ErrorCode.INVALID_RESPONSE, f'invalid embedding batch {index}'

async def test_selector_separates_chat_embedding_priority():
    provider = SimpleNamespace(id=uuid4(), code='local', is_enabled=True, base_url='http://localhost:11434')
    models = {kind: SimpleNamespace(id=uuid4(), code=kind, is_enabled=True, model_kind=kind, provider_model_name=kind, max_output_tokens=None) for kind in ('CHAT', 'EMBEDDING')}

    class Repo:

        async def policy_model(self, p, m):
            return (models[m], provider)
    selector = ModelSelector(Repo())
    policy = [{'provider_code': 'local', 'model_code': kind} for kind in ('EMBEDDING', 'CHAT')]
    request = SimpleNamespace(capability='assistant.answer', requested_max_output_tokens=10)
    assert (await selector.select(request, ai_models=policy)).model_kind == 'CHAT'
    request.capability = 'embedding.generate'
    assert (await selector.select(request, ai_models=policy)).model_kind == 'EMBEDDING'
    provider.is_enabled = False
    with pytest.raises(ExecutionError):
        await selector.select(request, ai_models=policy)

async def test_embedding_wrapper_uses_existing_execution_admission():
    seen = []

    class Execution:

        async def execute(self, request):
            seen.append(request)
            return ExecutionResult(uuid4(), 'SUCCEEDED', None, uuid4(), content='[[1,0],[0,1]]')
    service = EmbeddingService(Execution())
    tenant = uuid4()
    assert await service.embed(tenant, ['first', 'second']) == [[1, 0], [0, 1]]
    assert seen[0].tenant_id == tenant and seen[0].capability == 'embedding.generate'
    with pytest.raises(ExecutionError):
        await service.embed(tenant, ['x' * 8001])
    with pytest.raises(ExecutionError):
        await service.embed(tenant, ['x'] * 33)
    assert len(seen) == 1

def test_vector_math_is_bounded_and_rejects_mixed_spaces():
    assert cosine([1e+300, 0], [1e+300, 0]) == 1
    assert cosine([1, 0], [0, 1]) == 0
    with pytest.raises(ExecutionError):
        cosine([1], [1, 0])
    with pytest.raises(ExecutionError):
        cosine([0], [1])

def test_semantic_candidate_and_context_sql_keep_tenant_eligibility_and_bounds():
    tenant = uuid4()
    retrieval = RetrievalRequest(tenant_id=tenant, query='hello', external_source_ids=('company', 'association'), source_types=('COMPANY_PUBLIC_PROFILE',))
    statement = PostgresContextRetriever(None, SETTINGS).statement(retrieval, match_only=False, limit=31)
    compiled = statement.compile(dialect=postgresql.dialect())
    assert 'tenant_id =' in str(compiled) and 'is_active IS true' in str(compiled) and ('expires_at' in str(compiled))
    assert 'external_source_id IN' in str(compiled) and 31 in compiled.params.values()
    request = MatchRequest(tenant_id=tenant, subject_type='NEED', external_subject_id='n', subject_version='1', query_text='solar panel', candidate_id_prefix='b2b:', exclude_external_candidate_ids=['b2b:own'], subject_direction='BUY', owner_company_id=uuid4())
    compiled = MatchingService(None, SETTINGS).units(prepare_match(request, SETTINGS)).compile(dialect=postgresql.dialect())
    assert 'tenant_id =' in str(compiled) and 'is_active IS true' in str(compiled) and ('expires_at' in str(compiled))
    assert 'NOT IN' in str(compiled) and 'LIKE' in str(compiled) and (tenant in compiled.params.values())
    assert 'ai_match_units.direction =' in str(compiled) and 'SELL' in compiled.params.values() and ('POST' in compiled.params.values())
    assert 'PROFILE' not in compiled.params.values()
    lexical = MatchingService(None, SETTINGS).lexical(prepare_match(request, SETTINGS), 60).compile(dialect=postgresql.dialect())
    assert 'solar <-> panel' in compiled_values(lexical) and 60 in lexical.params.values()

class Session:

    def __init__(self, rows):
        self.rows = rows

    async def execute(self, statement):
        return SimpleNamespace(mappings=lambda: SimpleNamespace(all=lambda: self.rows))

class Sessions:

    def __init__(self, rows):
        self.rows = rows

    @asynccontextmanager
    async def __call__(self):
        yield Session(self.rows)

def hit(score, source_type='COMPANY_PUBLIC_PROFILE'):
    return ContextHit(uuid4(), uuid4(), uuid4(), source_type, 'company', 'profile', 'v1', None, 0, 'approved profile', 'hash', score)

async def test_hybrid_ranking_uses_vectors_not_lexical_order(monkeypatch):
    first, second = (replace(hit(0.9), content='lexical profile'), replace(hit(0.1), content='semantic profile'))
    statements = []
    model = uuid4()

    class VectorSession:

        async def execute(self, statement):
            compiled = statement.compile(dialect=postgresql.dialect())
            statements.append(compiled)
            for name, processor in compiled._bind_processors.items():
                processor(compiled.params[name])
            rows = [replace(second, score=1).__dict__, replace(first, score=0.2).__dict__] if '<=>' in str(compiled) else [first.__dict__, second.__dict__]
            return SimpleNamespace(mappings=lambda: SimpleNamespace(all=lambda: rows))

        async def scalars(self, statement):
            return SimpleNamespace(all=lambda: [first.chunk_id, second.chunk_id])

    class Pool:

        @asynccontextmanager
        async def __call__(self):
            yield VectorSession()

    async def embed(tenant, texts, **options):
        return (model, 'a' * 64, [[1, 0]])
    monkeypatch.setattr('app.services.hybrid_context_retriever.create_embedding_service', lambda *a: SimpleNamespace(embed_with_model=embed))
    tenant = uuid4()
    result = await HybridContextRetriever(SimpleNamespace(sessions=Pool()), SETTINGS).retrieve(RetrievalRequest(tenant_id=tenant, query='need', top_k=2))
    assert [x.chunk_id for x in result] == [second.chunk_id, first.chunk_id]
    assert '<=>' in str(statements[-1]) and 'vector_dims' in str(statements[-1])
    assert model in statements[-1].params.values() and tenant in statements[-1].params.values()

async def test_repeated_query_reuses_its_vector_without_another_embedding_call(monkeypatch):
    model = uuid4()
    calls = []
    first, second = (hit(0.2), hit(0.9))
    rows = [first.__dict__, second.__dict__]

    class Session:

        async def execute(self, statement):
            return SimpleNamespace(mappings=lambda: SimpleNamespace(all=lambda: rows))

        async def scalars(self, statement):
            return SimpleNamespace(all=lambda: [first.chunk_id, second.chunk_id])

    class Pool:

        @asynccontextmanager
        async def __call__(self):
            yield Session()

    async def embed(tenant, texts, **options):
        calls.append(tuple(texts))
        return (model, 'a' * 64, [[1, 0]])
    monkeypatch.setattr('app.services.hybrid_context_retriever.create_embedding_service', lambda *a: SimpleNamespace(embed_with_model=embed))
    tenant = uuid4()
    service = HybridContextRetriever(SimpleNamespace(sessions=Pool()), SETTINGS)
    await service.retrieve(RetrievalRequest(tenant_id=tenant, query='phí hội viên', top_k=2))
    await service.retrieve(RetrievalRequest(tenant_id=tenant, query='phí hội viên', top_k=2))
    assert calls == [('phí hội viên',)]
    await service.retrieve(RetrievalRequest(tenant_id=uuid4(), query='phí hội viên', top_k=2))
    assert len(calls) == 2
    disabled = Settings(_env_file=None, AI_ENVIRONMENT='Test', AI_QUERY_EMBEDDING_CACHE_SECONDS=0)
    await HybridContextRetriever(SimpleNamespace(sessions=Pool()), disabled).retrieve(RetrievalRequest(tenant_id=tenant, query='phí hội viên', top_k=2))
    assert len(calls) == 3

@pytest.mark.parametrize('code,fallback', [(ErrorCode.MODEL_NOT_CONFIGURED, True), (ErrorCode.ANALYSIS_LIMIT_REACHED, False), (ErrorCode.ENTITLEMENT_DENIED, False)])
async def test_hybrid_only_falls_back_when_embedding_is_not_configured(monkeypatch, code, fallback):
    values = [hit(0.5), hit(0), hit(0, 'ASSOCIATION_PROFILE')]
    database = SimpleNamespace(sessions=Sessions([x.__dict__ for x in values]))

    async def embed(*args, **kwargs):
        raise ExecutionError(code)
    monkeypatch.setattr('app.services.hybrid_context_retriever.create_embedding_service', lambda *a: SimpleNamespace(embed_with_model=embed))
    service = HybridContextRetriever(database, SETTINGS)
    request = RetrievalRequest(tenant_id=uuid4(), query='need', top_k=3)
    if fallback:
        assert len(await service.retrieve(request)) == 3
    else:
        with pytest.raises(ExecutionError) as error:
            await service.retrieve(request)
        assert error.value.code == code

def compiled_values(compiled):
    return [value for value in compiled.params.values() if isinstance(value, str)]

async def test_semantic_matching_closes_database_read_before_provider_call_and_keeps_scope(monkeypatch):
    tenant, one, two, model = (uuid4(), uuid4(), uuid4(), uuid4())
    shared = uuid4()

    def unit(candidate, external, score, identity=None):
        return dict(unit_id=identity or uuid4(), candidate_id=candidate, external_candidate_id=external, candidate_type='COMPANY', source_version='1', display_name=external, profile_sha256='a', score=score)
    active = False
    statements = []

    class Result:

        def __init__(self, rows):
            self.rows = rows

        def mappings(self):
            return SimpleNamespace(all=lambda: self.rows)

        def all(self):
            return self.rows

    class UnitSession:

        async def scalar(self, statement):
            statements.append(str(statement.compile(dialect=postgresql.dialect())))
            return None

        async def execute(self, statement):
            sql = str(statement.compile(dialect=postgresql.dialect()))
            statements.append(sql)
            if '<=>' in sql:
                return Result([unit(two, 'b2b:two', 0.95), unit(one, 'b2b:one', 0.4), unit(one, 'b2b:one', 0.9, shared)])
            if 'ts_rank_cd' in sql:
                return Result([unit(one, 'b2b:one', 0.3, shared)])
            if 'ai_match_units.content' in sql:
                return Result([])
            return Result([(one, '1', 'a'), (two, '1', 'b')])

    class Pool:

        @asynccontextmanager
        async def __call__(self):
            nonlocal active
            active = True
            try:
                yield UnitSession()
            finally:
                active = False

    async def entitlement(session, requested):
        assert requested == tenant

    async def embed_with_model(requested, texts, **options):
        assert not active and requested == tenant and (texts == ['need offer'])
        return (model, 'a' * 64, [[1, 0]])
    monkeypatch.setattr('app.services.entitlement.require_entitlement', entitlement)
    monkeypatch.setattr('app.services.embeddings.create_embedding_service', lambda *a: SimpleNamespace(embed_with_model=embed_with_model))
    request = MatchRequest(tenant_id=tenant, subject_type='NEED', external_subject_id='n', subject_version='1', query_text='need offer', top_k=2, subject_direction='SELL', owner_company_id=uuid4())
    before, ranked = await MatchingService(SimpleNamespace(sessions=Pool()), SETTINGS).semantic_snapshot(prepare_match(request, SETTINGS))
    assert before == ((one, '1', 'a'), (two, '1', 'b'))
    assert [r.external_candidate_id for r in ranked] == ['b2b:one', 'b2b:two']
    assert [round(r.score, 4) for r in ranked] == [round((0.9 + 0.2) / 1.2, 4), round(0.95 / 1.2, 4)]
    semantic = next((sql for sql in statements if '<=>' in sql))
    assert 'vector_dims' in semantic and 'ai_match_units.direction =' in semantic

async def test_association_stale_projection_does_not_ingest_or_reactivate_context(monkeypatch):
    from app.services.association_knowledge import AssociationKnowledge, AssociationProfile

    class Store:

        def __init__(self):
            self.calls = 0

        async def execute(self, statement):
            pass

        async def scalar(self, statement):
            self.calls += 1
            return SimpleNamespace(id=uuid4()) if self.calls == 1 else 'at:8:12'

    class Transaction:

        @asynccontextmanager
        async def begin(self):
            yield Store()
    called = []

    async def ingest(*args):
        called.append(args)
        raise AssertionError('Stale profile ingested')
    monkeypatch.setattr('app.services.association_knowledge.ContextIngestionService.ingest_in_session', ingest)
    body = AssociationProfile(tenant_id=uuid4(), tenant_version=9, profile_version=11, eligible=True, display_name='association')
    result = await AssociationKnowledge(SimpleNamespace(sessions=Transaction()), SETTINGS).ingest(body)
    assert result['status'] == 'STALE_IGNORED' and (not called)

async def test_multibyte_embedding_batch_is_bounded_before_execution():
    captured = []

    class Execution:

        async def execute(self, request):
            captured.append(request)
            return ExecutionResult(uuid4(), 'SUCCEEDED', None, uuid4(), content=json.dumps([[1, 0]] * 32))
    await EmbeddingService(Execution()).embed(uuid4(), ['中' * 8000] * 32)
    assert sum((len(x.content.encode()) for x in captured[0].messages)) <= 200000

@pytest.mark.parametrize('source_type', ['COMPANY_PUBLIC_PROFILE', 'ASSOCIATION_PROFILE'])
async def test_generic_ingestion_cannot_spoof_or_deactivate_owner_projections(source_type):
    from app.services.context_ingestion import ContextIngestionService
    from app.schemas.context import ContextIngestionRequest
    service = ContextIngestionService(SimpleNamespace(sessions=None), SETTINGS)
    tenant = uuid4()
    request = ContextIngestionRequest(tenant_id=tenant, source_type=source_type, external_source_id='source', external_document_id='profile', source_version='forged', content='profile')
    with pytest.raises(ExecutionError) as error:
        await service.ingest(request)
    assert error.value.code == ErrorCode.CONTEXT_INVALID_INPUT
    with pytest.raises(ExecutionError) as error:
        await service.deactivate_source(tenant, source_type, 'source')
    assert error.value.code == ErrorCode.CONTEXT_INVALID_INPUT

async def test_owner_profile_replay_refreshes_bounded_knowledge_lease_without_generic_ingestion(monkeypatch):
    from app.services.association_knowledge import AssociationKnowledge, AssociationProfile
    from app.db.base import utc_now
    captured = []

    class Store:

        async def execute(self, statement):
            pass

        async def scalar(self, statement):
            return None

    class Transaction:

        @asynccontextmanager
        async def begin(self):
            yield Store()

    async def ingest(self, session, request):
        captured.append(request)
        return SimpleNamespace(source_id=uuid4(), document_id=uuid4(), duplicate=False)
    monkeypatch.setattr('app.services.association_knowledge.ContextIngestionService.ingest_in_session', ingest)
    now = utc_now()
    body = AssociationProfile(tenant_id=uuid4(), tenant_version=1, profile_version=1, eligible=True, display_name='association')
    assert (await AssociationKnowledge(SimpleNamespace(sessions=Transaction()), SETTINGS).ingest(body))['status'] == 'APPLIED'
    assert 295 <= (captured[0].expires_at - now).total_seconds() <= 305
