"""Cache correctness with fakes and compiled SQL only: no database or provider IO."""
import json
from contextlib import asynccontextmanager
from dataclasses import replace
from datetime import timedelta
from types import SimpleNamespace
from uuid import uuid4

import pytest
from sqlalchemy.dialects import postgresql

from usage_policy_helpers import PolicySettings as Settings
from app.db.base import utc_now
from app.models import AiEngagementAnalysis, AiExecution
from app.prompts.registry import PROMPTS
from app.schemas.advisory import EngagementRequest
from app.services.engagement_analysis import EngagementAnalysisService
from app.services.engagement_cache import EngagementResultCache, request_identity
from app.services.errors import ErrorCode, ExecutionError
from app.services.recommendation_service import hash_json


SETTINGS = Settings(_env_file=None, AI_ENVIRONMENT="Test", AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE="ASSOCIATION_UPLOAD")
PROMPT = PROMPTS["engagement.analysis"]


@pytest.fixture(autouse=True)
def pinned_deployment_policy(monkeypatch):
    from usage_policy_helpers import deployment_policy
    monkeypatch.setattr('app.services.usage_policy.effective_settings', deployment_policy)
    @asynccontextmanager
    async def serialized(self, identity, **kwargs): yield
    monkeypatch.setattr('app.services.conversations.ConversationService.serialized', serialized)


def request(**changes):
    values = dict(tenant_id=uuid4(), subject_type="MEMBERSHIP", external_subject_id="company",
        subject_version="projection-1", interaction_summary="Observed activity: one event.",
        retrieval_query="approved evidence", correlation_id="request-1", idempotency_key="job-1")
    values.update(changes)
    return EngagementRequest(**values)


def analysis(body, **changes):
    values = dict(id=uuid4(), execution_id=uuid4(), tenant_id=body.tenant_id,
        subject_type=body.subject_type, external_subject_id=body.external_subject_id,
        subject_version=body.subject_version, idempotency_key=body.idempotency_key,
        request_fingerprint=hash_json(request_identity(body, body.interaction_summary, PROMPT, SETTINGS)),
        input_fingerprint="a" * 64, context_fingerprint="b" * 64, cache_fingerprint="c" * 64,
        cache_expires_at=utc_now() + timedelta(seconds=200), retrieved_chunk_count=1,
        prompt_key=PROMPT.key, prompt_version=PROMPT.version, engagement_level="MEDIUM",
        rationale_text="Hoạt động được ghi nhận trong kỳ.", rationale_sha256="d" * 64,
        created_at=utc_now() - timedelta(seconds=100))
    values.update(changes)
    return AiEngagementAnalysis(**values)


class Session:
    def __init__(self, *, scalars=(), rows=(), entitlement=None):
        self.scalars = list(scalars)
        self.rows = list(rows)
        self.entitlement = entitlement
        self.statements, self.added, self.gets = [], [], []
        self.flushes = 0

    async def scalar(self, statement):
        self.statements.append(statement)
        return self.scalars.pop(0) if self.scalars else None

    async def execute(self, statement, *parameters):
        self.statements.append(statement)
        rows = self.rows.pop(0) if self.rows else []
        return SimpleNamespace(mappings=lambda: SimpleNamespace(all=lambda: rows))

    async def get(self, model, identity):
        self.gets.append((model, identity))
        return self.entitlement

    def add(self, row):
        self.added.append(row)

    async def flush(self):
        self.flushes += 1


class Sessions:
    def __init__(self, session):
        self.session = session
        self.transactions = 0

    @asynccontextmanager
    async def __call__(self):
        yield self.session

    @asynccontextmanager
    async def begin(self):
        self.transactions += 1
        yield self.session


def database(session):
    return SimpleNamespace(sessions=Sessions(session))


def entitlement(**changes):
    values = dict(is_entitled=True, effective_from=utc_now() - timedelta(days=1),
        effective_until=utc_now() + timedelta(minutes=5), source_evaluated_at=utc_now(),
        source_subscription_id=uuid4(), source_plan_version_id=uuid4(), source_revision=4,
        ai_models=[dict(provider_code="local", model_code="chat")], ai_usage_limits=dict(analyses_per_month=10000))
    values.update(changes)
    return SimpleNamespace(**values)


def model_metadata(**changes):
    values = dict(provider="local", model="chat", provider_enabled=True, model_enabled=True,
        model_kind="CHAT", provider_updated="2026-10-15T00:00:00Z", model_updated="2026-10-15T00:00:00Z", base_url="http://localhost:11434/v1",
        credential_updated_at=None, provider_model_name="qwen", context_window=8192, max_output_tokens=512)
    values.update(changes)
    return values


def context_metadata(**changes):
    values = dict(source_id=uuid4(), source_type="APPROVED", external_source_id="approved-source",
        source_updated="2026-10-15T00:00:00Z", document_id=uuid4(), source_version="1",
        external_document_id="approved-document", document_hash="a" * 64, title="Evidence",
        document_updated="2026-10-15T00:00:00Z", expires_at=None, chunk_id=uuid4(),
        chunk_index=0, chunk_hash="b" * 64)
    values.update(changes)
    return values


def forbidden_grounding():
    async def forbidden(*args, **kwargs):
        raise AssertionError("A cache hit must not invoke retrieval, embeddings or the provider")
    return SimpleNamespace(prepare=forbidden, execution=SimpleNamespace(execute=forbidden))


async def test_same_key_replay_returns_before_metadata_retrieval_and_provider():
    body = request()
    saved = analysis(body)
    session = Session(scalars=[saved], entitlement=entitlement())
    result = await EngagementAnalysisService(database(session), forbidden_grounding(), SETTINGS).analyze(body)
    assert result.analysis_id == saved.id and result.duplicate
    assert result.rationale_text == saved.rationale_text
    assert len(session.statements) == 1 and not session.rows and not session.added
    assert session.gets[0][1] == (body.tenant_id, "ADVANCED_ANALYTICS")


async def test_cross_key_cache_hit_binds_new_key_without_provider_or_quota(monkeypatch):
    body = request()
    source = analysis(body, idempotency_key="previous-job")
    session = Session(scalars=[None, source, None, None],
        rows=[[model_metadata()], [context_metadata()]], entitlement=entitlement())
    locks = []
    async def lock(session, tenant):
        locks.append(tenant)
    monkeypatch.setattr("app.services.engagement_cache.lock_tenant", lock)
    result = await EngagementAnalysisService(database(session), forbidden_grounding(), SETTINGS).analyze(body)
    assert result.duplicate and result.analysis_id != source.id and result.execution_id != source.execution_id
    assert result.rationale_text == source.rationale_text and locks == [body.tenant_id]
    execution, alias = session.added
    assert isinstance(execution, AiExecution) and isinstance(alias, AiEngagementAnalysis)
    assert execution.status == "SUCCEEDED" and execution.provider_id is None and execution.model_id is None
    assert alias.idempotency_key == body.idempotency_key and alias.execution_id == execution.id
    assert alias.request_fingerprint == hash_json(request_identity(body, body.interaction_summary, PROMPT, SETTINGS))
    assert alias.cache_expires_at == source.cache_expires_at  # Hits cannot extend the origin's TTL.
    assert len(session.added) == 2 and len(session.gets) == 4  # Every short cache stage authorizes again.


async def test_cache_miss_runs_preparation_and_persists_original_result(monkeypatch):
    body = request(idempotency_key=None)
    session = Session(rows=[[model_metadata()], []], entitlement=entitlement())
    prepared, calls = [], []
    grounding = SimpleNamespace(retrieval_query=body.retrieval_query, top_k=5, source_types=None,
        context_fingerprint="e" * 64, retrieved_chunk_count=1)
    async def prepare(command, **options):
        prepared.append(command)
        return command, grounding
    async def execute(command, **options):
        calls.append(command)
        identity = uuid4()
        await options["success_writer"](session, identity,
            json.dumps(dict(engagement_level="MEDIUM", rationale="Hoạt động trong kỳ.")))
        return SimpleNamespace(execution_id=identity, duplicate=False)
    async def find_result(*args, **kwargs):
        row = session.added[-1]
        row.id = uuid4()
        return row
    monkeypatch.setattr("app.services.engagement_analysis.find_result", find_result)
    service = EngagementAnalysisService(database(session), SimpleNamespace(prepare=prepare,
        execution=SimpleNamespace(execute=execute)), SETTINGS)
    result = await service.analyze(body)
    assert not result.duplicate and len(prepared) == len(calls) == 1
    assert calls[0].requested_max_output_tokens == SETTINGS.engagement_max_output_tokens
    saved = session.added[-1]
    assert saved.cache_fingerprint is None and saved.cache_expires_at is None
    assert saved.request_fingerprint and saved.prompt_version == PROMPT.version


@pytest.mark.parametrize("changed_during_preparation", [False, True])
async def test_provider_result_is_reusable_only_if_evidence_manifest_stayed_stable(monkeypatch, changed_during_preparation):
    body, model, before = request(idempotency_key=None), model_metadata(), context_metadata()
    after = dict(before, chunk_hash="e" * 64) if changed_during_preparation else dict(before)
    session = Session(rows=[[model], [before], [model], [after]], entitlement=entitlement())
    grounding = SimpleNamespace(retrieval_query=body.retrieval_query, top_k=5, source_types=None,
        context_fingerprint="e" * 64, retrieved_chunk_count=1)
    async def prepare(command, **options):
        return command, grounding
    async def execute(command, **options):
        identity = uuid4()
        await options["success_writer"](session, identity,
            json.dumps(dict(engagement_level="MEDIUM", rationale="Hoạt động trong kỳ.")))
        return SimpleNamespace(execution_id=identity, duplicate=False)
    async def find_result(*args, **kwargs):
        session.added[-1].id = uuid4()
        return session.added[-1]
    monkeypatch.setattr("app.services.engagement_analysis.find_result", find_result)
    start = utc_now()
    await EngagementAnalysisService(database(session), SimpleNamespace(prepare=prepare,
        execution=SimpleNamespace(execute=execute)), SETTINGS).analyze(body)
    saved = session.added[-1]
    if changed_during_preparation:
        assert saved.cache_fingerprint is None and saved.cache_expires_at is None
    else:
        assert saved.cache_fingerprint and saved.cache_expires_at >= start + timedelta(seconds=300)
        assert saved.cache_expires_at <= utc_now() + timedelta(seconds=300)


@pytest.mark.parametrize("changes", [dict(subject_version="projection-2"),
    dict(interaction_summary="Different observed activity."), dict(retrieval_query="different evidence")])
async def test_key_reused_for_changed_input_conflicts_before_provider(changes):
    body = request()
    saved = analysis(body)
    session = Session(scalars=[saved], entitlement=entitlement())
    with pytest.raises(ExecutionError) as failure:
        await EngagementAnalysisService(database(session), forbidden_grounding(), SETTINGS).analyze(body.model_copy(update=changes))
    assert failure.value.code == ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT
    assert not session.added and len(session.statements) == 1


@pytest.mark.parametrize("changes", [dict(top_k=11), dict(retrieval_query="   "),
    dict(source_types=("invalid category",)), dict(external_source_ids=(" ",))])
async def test_cache_replay_still_rejects_invalid_retrieval(changes):
    body = request().model_copy(update=changes)
    session = Session(entitlement=entitlement())
    with pytest.raises(ExecutionError) as failure:
        await EngagementAnalysisService(database(session), forbidden_grounding(), SETTINGS).analyze(body)
    assert failure.value.code == ErrorCode.CONTEXT_INVALID_INPUT
    assert not session.statements and not session.gets


async def test_cache_replay_still_rejects_oversized_interaction_summary():
    body = request(interaction_summary="x" * (SETTINGS.engagement_max_input_chars + 1))
    session = Session(entitlement=entitlement())
    with pytest.raises(ExecutionError) as failure:
        await EngagementAnalysisService(database(session), forbidden_grounding(), SETTINGS).analyze(body)
    assert failure.value.code == ErrorCode.ENGAGEMENT_INVALID_INPUT
    assert not session.statements and not session.gets


@pytest.mark.parametrize("state", [dict(is_entitled=False), dict(effective_until=utc_now() - timedelta(seconds=1)),
    dict(effective_until=None), dict(effective_from=utc_now() + timedelta(days=1))])
@pytest.mark.parametrize("operation", ["replay", "fingerprint", "find", "bind"])
async def test_cached_results_never_bypass_current_entitlement(state, operation):
    body = request()
    session = Session(entitlement=entitlement(**state))
    cache = EngagementResultCache(database(session), SETTINGS)
    if operation == "replay":
        call = cache.replay(body, "a" * 64)
    elif operation == "fingerprint":
        call = cache.fingerprint(body, body.interaction_summary, PROMPT)
    elif operation == "find":
        call = cache.find(body, "c" * 64)
    else:
        call = cache.bind(body, analysis(body), "a" * 64, PROMPT)
    with pytest.raises(ExecutionError) as failure:
        await call
    assert failure.value.code == ErrorCode.ENTITLEMENT_DENIED and not session.added


@pytest.mark.parametrize("changes", [dict(tenant_id=uuid4()), dict(subject_type="OTHER"),
    dict(external_subject_id="another-company"), dict(subject_version="projection-2"),
    dict(top_k=3), dict(source_types=("OTHER",)), dict(external_source_ids=("other-source",))])
def test_stable_request_identity_includes_all_evidence_scope(changes):
    body = request()
    before = request_identity(body, body.interaction_summary, PROMPT, SETTINGS)
    after = request_identity(body.model_copy(update=changes), body.interaction_summary, PROMPT, SETTINGS)
    assert hash_json(before) != hash_json(after)


def test_request_identity_excludes_transport_keys_but_tracks_prompt_and_limits():
    body = request(source_types=("B", "A", "B"), external_source_ids=("two", "one"))
    baseline = request_identity(body, body.interaction_summary, PROMPT, SETTINGS)
    replay = request_identity(body.model_copy(update=dict(idempotency_key="another-key", correlation_id="another-trace",
        source_types=("A", "B"), external_source_ids=("one", "two"))), body.interaction_summary, PROMPT, SETTINGS)
    assert baseline == replay
    for prompt in (replace(PROMPT, version="next"), replace(PROMPT, instruction="Changed interpretation.")):
        assert baseline != request_identity(body, body.interaction_summary, prompt, SETTINGS)
    limits = SETTINGS.model_copy(update=dict(engagement_max_rationale_chars=400))
    assert baseline != request_identity(body, body.interaction_summary, PROMPT, limits)


@pytest.mark.parametrize("dimension", ["context", "provider", "model", "credentials", "subscription", "plan", "priority", "tokens"])
async def test_versioned_cache_invalidates_context_model_and_package_changes(dimension):
    body, policy, model, context = request(), entitlement(), model_metadata(), context_metadata()
    async def fingerprint():
        session = Session(rows=[[dict(model)], [dict(context)]], entitlement=policy)
        return await EngagementResultCache(database(session), SETTINGS).fingerprint(body, body.interaction_summary, PROMPT)
    before = await fingerprint()
    if dimension == "context": context["chunk_hash"] = "e" * 64
    elif dimension == "provider": model["base_url"] = "http://localhost:11435/v1"
    elif dimension == "model": model["provider_model_name"] = "different-model"
    elif dimension == "credentials": model["credential_updated_at"] = "2026-10-16T00:00:00Z"
    elif dimension == "subscription": policy.source_subscription_id = uuid4()
    elif dimension == "plan": policy.source_plan_version_id = uuid4()
    elif dimension == "priority": policy.ai_models = [dict(provider_code="other", model_code="backup"), *policy.ai_models]
    else: policy.ai_usage_limits = dict(monthly=20000)
    assert before and before != await fingerprint()


async def test_entitlement_lease_refresh_does_not_invalidate_unchanged_policy():
    body, policy, model, context = request(), entitlement(), model_metadata(), context_metadata()
    async def fingerprint():
        session = Session(rows=[[model], [context]], entitlement=policy)
        return await EngagementResultCache(database(session), SETTINGS).fingerprint(body, body.interaction_summary, PROMPT)
    before = await fingerprint()
    policy.effective_until += timedelta(minutes=3)
    policy.source_revision += 1
    policy.source_evaluated_at = utc_now()
    assert before == await fingerprint()


async def test_manifest_query_matches_tenant_eligibility_and_uploaded_document_boundary():
    body = request(source_types=("APPROVED",), external_source_ids=("approved-source",))
    session = Session(rows=[[model_metadata()], [context_metadata()]], entitlement=entitlement())
    await EngagementResultCache(database(session), SETTINGS).fingerprint(body, body.interaction_summary, PROMPT)
    compiled = session.statements[1].compile(dialect=postgresql.dialect())
    sql, values = str(compiled), compiled.params
    assert "ai_context_sources.tenant_id =" in sql and body.tenant_id in values.values()
    assert "ai_context_sources.is_active IS true" in sql and "ai_context_documents.is_active IS true" in sql
    assert "expires_at IS NULL OR ai_context_documents.expires_at >" in sql
    assert "source_type IN" in sql and "external_source_id IN" in sql and "source_type !=" in sql
    assert "ASSOCIATION_UPLOAD" in values.values() and 4097 in values.values()
    assert "content_text" not in sql and "embedding" not in sql  # Metadata lookup cannot trigger model IO.


async def test_result_lookup_requires_current_fingerprint_without_charging_after_ttl():
    body = request()
    session = Session(entitlement=entitlement())
    await EngagementResultCache(database(session), SETTINGS).find(body, "c" * 64)
    compiled = session.statements[0].compile(dialect=postgresql.dialect())
    sql, values = str(compiled), compiled.params
    for column in ("tenant_id", "subject_type", "external_subject_id", "cache_fingerprint"):
        assert f"ai_engagement_analyses.{column} =" in sql
    assert body.tenant_id in values.values() and "company" in values.values()
    assert "cache_expires_at >" not in sql and "created_at >=" not in sql and "LIMIT" in sql


@pytest.mark.parametrize("rows", [[], [context_metadata()] * 4097])
async def test_empty_or_oversized_context_manifest_is_uncacheable(rows):
    body = request()
    session = Session(rows=[[model_metadata()], rows], entitlement=entitlement())
    assert await EngagementResultCache(database(session), SETTINGS).fingerprint(body, body.interaction_summary, PROMPT) is None


@pytest.mark.parametrize("changes", [dict(provider_enabled=False), dict(model_enabled=False), dict(model_kind="EMBEDDING")])
async def test_cache_cannot_reuse_result_when_no_enabled_chat_model_remains(changes):
    body = request()
    session = Session(rows=[[model_metadata(**changes)]], entitlement=entitlement())
    with pytest.raises(ExecutionError) as failure:
        await EngagementResultCache(database(session), SETTINGS).fingerprint(body, body.interaction_summary, PROMPT)
    assert failure.value.code == ErrorCode.MODEL_NOT_CONFIGURED


async def test_binding_unchanged_origin_after_ttl_reuses_without_provider_charge(monkeypatch):
    body = request()
    session = Session(entitlement=entitlement())
    async def lock(*args): pass
    monkeypatch.setattr("app.services.engagement_cache.lock_tenant", lock)
    cached = analysis(body, cache_expires_at=utc_now() - timedelta(seconds=1))
    bound = await EngagementResultCache(database(session), SETTINGS).bind(body, cached, "f" * 64, PROMPT)
    assert bound.rationale_text == cached.rationale_text
    execution = next(row for row in session.added if isinstance(row, AiExecution))
    assert execution.resolution_kind == 'CACHE' and execution.model_id is None


async def test_binding_never_steals_running_provider_claim(monkeypatch):
    body, identity = request(), uuid4()
    session = Session(scalars=[None, SimpleNamespace(id=identity, request_fingerprint="f" * 64, status="RUNNING")], entitlement=entitlement())
    async def lock(*args): pass
    monkeypatch.setattr("app.services.engagement_cache.lock_tenant", lock)
    with pytest.raises(ExecutionError) as failure:
        await EngagementResultCache(database(session), SETTINGS).bind(body, analysis(body), "f" * 64, PROMPT)
    assert failure.value.code == ErrorCode.ADVISORY_IN_PROGRESS and failure.value.execution_id == identity
    assert not session.added


async def test_concurrent_binding_replays_existing_alias_instead_of_inserting_another(monkeypatch):
    body = request()
    saved = analysis(body)
    session = Session(scalars=[saved], entitlement=entitlement())
    async def lock(*args): pass
    monkeypatch.setattr("app.services.engagement_cache.lock_tenant", lock)
    row = await EngagementResultCache(database(session), SETTINGS).bind(body, analysis(body), saved.request_fingerprint, PROMPT)
    assert row is saved and not session.added and session.flushes == 0


async def test_binding_rejects_conflicting_existing_provider_claim(monkeypatch):
    body = request()
    session = Session(scalars=[None, SimpleNamespace(id=uuid4(), request_fingerprint="e" * 64)], entitlement=entitlement())
    async def lock(*args): pass
    monkeypatch.setattr("app.services.engagement_cache.lock_tenant", lock)
    with pytest.raises(ExecutionError) as failure:
        await EngagementResultCache(database(session), SETTINGS).bind(body, analysis(body), "f" * 64, PROMPT)
    assert failure.value.code == ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT and not session.added


@pytest.mark.parametrize("status,code", [("FAILED", ErrorCode.TIMEOUT),
    ("CANCELLED", ErrorCode.UNAVAILABLE), ("SUCCEEDED", ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE)])
async def test_binding_does_not_resurrect_terminal_provider_claim(monkeypatch, status, code):
    body, identity = request(), uuid4()
    claim = SimpleNamespace(id=identity, request_fingerprint="f" * 64, status=status,
        error_code=code.value if status != "SUCCEEDED" else None)
    session = Session(scalars=[None, claim], entitlement=entitlement())
    async def lock(*args): pass
    monkeypatch.setattr("app.services.engagement_cache.lock_tenant", lock)
    with pytest.raises(ExecutionError) as failure:
        await EngagementResultCache(database(session), SETTINGS).bind(body, analysis(body), "f" * 64, PROMPT)
    assert failure.value.code == code and failure.value.execution_id == identity
    assert not session.added


@pytest.mark.parametrize("stored_caller,caller,old_context,new_context,accepted", [
    ("a" * 64, "a" * 64, "b" * 64, "c" * 64, True),
    ("a" * 64, "d" * 64, "b" * 64, "b" * 64, False),
    (None, "a" * 64, "b" * 64, "b" * 64, True),
    (None, "a" * 64, "b" * 64, "c" * 64, False),
])
async def test_concurrent_result_lookup_uses_stable_caller_identity_and_preserves_legacy_context(stored_caller,
        caller, old_context, new_context, accepted):
    from app.services.advisory_support import find_result
    body = request()
    row = analysis(body, request_fingerprint=stored_caller, input_fingerprint=old_context)
    session = Session(scalars=[row])
    operation = find_result(database(session), AiEngagementAnalysis,
        [AiEngagementAnalysis.tenant_id == body.tenant_id], new_context,
        ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT, tenant_id=body.tenant_id, caller_fingerprint=caller)
    if accepted:
        assert await operation is row
    else:
        with pytest.raises(ExecutionError) as failure:
            await operation
        assert failure.value.code == ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT


def test_historical_rows_keep_existing_context_aware_replay_path():
    body = request()
    assert EngagementResultCache.check_replay(analysis(body, request_fingerprint=None), "a" * 64) is None


async def test_disabled_reusable_cache_still_supports_exact_idempotent_replay():
    body = request()
    settings = SETTINGS.model_copy(update=dict(engagement_cache_seconds=0))
    session = Session(scalars=[analysis(body)], entitlement=entitlement())
    result = await EngagementAnalysisService(database(session), forbidden_grounding(), settings).analyze(body)
    assert result.duplicate and len(session.statements) == 1


def test_engagement_rationale_must_be_vietnamese():
    from app.services.output_validation import EngagementAnalysisOutputValidator, looks_vietnamese
    validator = EngagementAnalysisOutputValidator(3000, vietnamese=True)
    vietnamese = ("Doanh nghiệp đạt 52,94/100 điểm hoạt động trong 30 ngày. "
                  "Điểm chủ yếu đến từ khảo sát, check-in sự kiện và kết nối B2B.")
    assert json.loads(validator.validate(json.dumps({"engagement_level": "MEDIUM", "rationale": vietnamese})))["rationale"] == vietnamese
    for english in ("Score: 52.94; Risk level: MEDIUM, indicating moderate activity based on available interaction data points.",
                    "Công ty Minh Phát shows moderate activity based on the supplied interaction data points."):
        assert not looks_vietnamese(english)
        with pytest.raises(ExecutionError) as failed:
            validator.validate(json.dumps({"engagement_level": "MEDIUM", "rationale": english}))
        assert failed.value.code == ErrorCode.ENGAGEMENT_INVALID_RESPONSE
    assert EngagementAnalysisOutputValidator(3000).validate(json.dumps({"engagement_level": "LOW", "rationale": "Limited evidence."}))
