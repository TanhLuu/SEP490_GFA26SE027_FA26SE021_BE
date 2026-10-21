from datetime import timedelta
from contextlib import asynccontextmanager
from types import SimpleNamespace
from uuid import uuid4

import httpx
import pytest
from pydantic import ValidationError

from app.core.config import Settings
from app.db.base import utc_now
from app.grpc_gen.ai_service_pb2 import SyncEntitlementsRequest
from app.providers.endpoints import openai_endpoint
from app.schemas.entitlement import EntitlementSnapshot
from app.services.entitlement import require_selected_model
from app.services.errors import ErrorCode, ExecutionError
from app.services.model_selector import ModelSelector
from app.services.provider_connection import ProviderConnectionTester
from app.services.execution_service import ExecutionService


def provider(code="local", **changes):
    return dict(code=code, base_url="http://localhost:11434/v1", provider_kind="LOCAL",
                adapter_type="OPENAI_COMPATIBLE", **changes)


@pytest.mark.parametrize("root", ["http://localhost:11434", "http://localhost:11434/v1/"])
async def test_connection_normalizes_v1_and_only_performs_metadata_get(root):
    calls = []
    def upstream(request):
        calls.append(request)
        return httpx.Response(200, json={"data": [{"id": "qwen"}]})
    result = await ProviderConnectionTester(Settings(AI_ENVIRONMENT="Test"), transport=httpx.MockTransport(upstream)).test(
        {**provider(), "base_url": root}, {"code": "chat", "provider_model_name": "qwen"})
    assert result["success"] and result["model_available"]
    assert len(calls) == 1 and calls[0].method == "GET"
    assert calls[0].url.path == "/v1/models" and not calls[0].content
    assert openai_endpoint(root, "chat/completions").endswith("/v1/chat/completions")


@pytest.mark.parametrize("status,body,code", [
    (401, {}, "AI_CONNECTION_AUTH_REJECTED"),
    (429, {}, "AI_CONNECTION_RATE_LIMITED"),
    (404, {}, "AI_CONNECTION_MODELS_UNSUPPORTED"),
    (200, {"data": []}, "AI_CONNECTION_MODEL_NOT_FOUND"),
    (200, {"data": "bad"}, "AI_CONNECTION_INVALID_RESPONSE"),
])
async def test_connection_safe_failures_do_not_expose_upstream_body(status, body, code):
    body["secret"] = "upstream-sensitive"
    result = await ProviderConnectionTester(Settings(AI_ENVIRONMENT="Test"), transport=httpx.MockTransport(
        lambda request: httpx.Response(status, json=body))).test(provider(), {"code": "chat", "provider_model_name": "qwen"})
    assert not result["success"] and result["code"] == code
    assert "upstream-sensitive" not in str(result)


async def test_connection_never_follows_redirect_and_checks_no_completion():
    calls = []
    def upstream(request):
        calls.append(request)
        return httpx.Response(302, headers={"Location": "https://elsewhere.invalid/"})
    result = await ProviderConnectionTester(Settings(AI_ENVIRONMENT="Test"), transport=httpx.MockTransport(upstream)).test(provider())
    assert not result["success"] and len(calls) == 1


class Repository:
    def __init__(self):
        self.config = SimpleNamespace(is_enabled=True, max_output_tokens=100, default_model_id=uuid4())
        self.rows = {}
        self.calls = []
    async def tenant_configuration(self, tenant):
        return self.config
    async def policy_model(self, provider, model):
        self.calls.append(model)
        return self.rows.get((provider, model), (None, None))


async def test_priority_skips_disabled_candidate_and_never_uses_tenant_default():
    repo = Repository()
    owner = SimpleNamespace(id=uuid4(), code="local", is_enabled=True, adapter_type="OPENAI_COMPATIBLE",
                            base_url="http://localhost:11434", provider_kind="LOCAL")
    def model(code, enabled):
        return SimpleNamespace(id=uuid4(), code=code, is_enabled=enabled, model_kind="CHAT", provider_model_name=code, max_output_tokens=50)
    repo.rows = {("local", "first"): (model("first", False), owner),
                 ("local", "second"): (model("second", True), owner),
                 ("local", "third"): (model("third", True), owner)}
    request = SimpleNamespace(tenant_id=uuid4(), requested_max_output_tokens=80)
    selected = await ModelSelector(repo, "Test").select(request, ai_models=[
        {"provider_code": "local", "model_code": c} for c in ("first", "second", "third")])
    assert selected.model_code == "second" and selected.max_output_tokens == 50
    assert repo.calls == ["first", "second"]


async def test_empty_package_policy_denies_even_when_tenant_has_default():
    with pytest.raises(ExecutionError) as error:
        await ModelSelector(Repository(), "Test").select(SimpleNamespace(tenant_id=uuid4()), ai_models=[])
    assert error.value.code == ErrorCode.MODEL_NOT_CONFIGURED


def test_new_policy_recheck_rejects_a_model_removed_before_admission():
    with pytest.raises(ExecutionError):
        require_selected_model(SimpleNamespace(ai_models=[{"provider_code": "local", "model_code": "new"}]),
                               SimpleNamespace(provider_code="local", model_code="old"))


def test_signed_snapshot_preserves_priority_and_rejects_duplicates_and_grpc_null_distinction():
    now = utc_now()
    data = dict(tenant_id=uuid4(), capability_code="AI_ACCESS", is_entitled=True,
                effective_until=now + timedelta(seconds=120), source_subscription_id=uuid4(),
                source_plan_version_id=uuid4(), source_revision=1, source_evaluated_at=now,
                ai_models=[{"provider_code": "local", "model_code": "second"}, {"provider_code": "local", "model_code": "first"}])
    snapshot = EntitlementSnapshot(**data)
    assert snapshot.model_dump()["ai_models"] == data["ai_models"]
    with pytest.raises(ValidationError):
        EntitlementSnapshot(**{**data, "ai_models": [data["ai_models"][0]] * 2})
    grpc = SyncEntitlementsRequest()
    assert not grpc.HasField("ai_models_json")
    grpc.ai_models_json = "[]"
    decoded = SyncEntitlementsRequest.FromString(grpc.SerializeToString())
    assert decoded.HasField("ai_models_json") and decoded.ai_models_json == "[]"


@pytest.mark.parametrize("failure,policy_enabled,expected_calls,uncertain,second_failure,advance_failure", [
    (ExecutionError(ErrorCode.TIMEOUT), True, ["first", "second"], 50, None, None),
    (ExecutionError(ErrorCode.UNAVAILABLE), True, ["first", "second"], 50, None, None),
    (ExecutionError(ErrorCode.REJECTED, provider_retryable=True), True, ["first", "second"], 0, None, None),
    (ExecutionError(ErrorCode.INVALID_RESPONSE), True, ["first"], 50, None, None),
    (ExecutionError(ErrorCode.REJECTED), True, ["first"], 0, None, None),
    (ExecutionError(ErrorCode.TIMEOUT), True, ["first", "second"], 80, ExecutionError(ErrorCode.TIMEOUT), None),
    (ExecutionError(ErrorCode.TIMEOUT), True, ["first", "second"], 50, ExecutionError(ErrorCode.REJECTED), None),
    (ExecutionError(ErrorCode.TIMEOUT), True, ["first"], 50, None, ExecutionError(ErrorCode.TOKEN_BUDGET_EXCEEDED)),
    (ExecutionError(ErrorCode.TIMEOUT), True, ["first"], 50, None, ExecutionError(ErrorCode.ENTITLEMENT_DENIED)),
])
async def test_provider_failover_is_package_scoped_and_never_repairs_invalid_output(monkeypatch, failure, policy_enabled, expected_calls, uncertain, second_failure, advance_failure):
    from usage_policy_helpers import deployment_policy
    monkeypatch.setattr('app.services.usage_policy.effective_settings', deployment_policy)
    from app.providers.base import ProviderCompletion
    policy = [{"provider_code": "local", "model_code": name} for name in ("first", "second")]
    repo = Repository()
    owner = SimpleNamespace(id=uuid4(), code="local", is_enabled=True, adapter_type="OPENAI_COMPATIBLE",
                            base_url="http://localhost:11434", provider_kind="LOCAL")
    repo.rows = {("local", name): (SimpleNamespace(id=uuid4(), code=name, is_enabled=True,
        model_kind="CHAT", provider_model_name=name, max_output_tokens=50), owner) for name in ("first", "second")}
    @asynccontextmanager
    async def sessions():
        yield object()
    async def entitlement(session, tenant):
        return SimpleNamespace(ai_models=policy if policy_enabled else None, ai_token_policy={})
    monkeypatch.setattr("app.services.execution_service.require_entitlement", entitlement)
    selector = ModelSelector(repo, "Test")
    if not policy_enabled:
        original = selector.select
        async def legacy(request):
            return await original(request, ai_models=policy)
        monkeypatch.setattr(selector, "select", legacy)
    calls, finished, advanced, claims = [], [], [], []
    class Transport:
        async def complete(self, selection, messages, credential, **kwargs):
            calls.append(selection.model_code)
            if selection.model_code == "first":
                raise failure
            if second_failure is not None:
                raise second_failure
            return ProviderCompletion("success", 2, 3, 5)
    service = ExecutionService(SimpleNamespace(sessions=sessions), selector,
                               Transport(), SimpleNamespace(resolve=lambda reference: None))
    identity = uuid4()
    async def claim(*args, **kwargs):
        claims.append(identity)
        return identity, 50
    async def advance(identity, request, selection, **kwargs):
        advanced.append((identity, selection.model_code, kwargs))
        if advance_failure is not None:
            raise advance_failure
        return 30
    async def finish(identity, status, code=None, **kwargs):
        finished.append((identity, status, code, kwargs))
    monkeypatch.setattr(service, "_claim", claim)
    monkeypatch.setattr(service, "_advance_attempt", advance)
    monkeypatch.setattr(service, "_finish", finish)
    request = SimpleNamespace(tenant_id=uuid4(), requested_max_output_tokens=80, idempotency_key=None, messages=(), capability="assistant.grounded")
    request.model_copy = lambda update: SimpleNamespace(**{**vars(request), **update})
    if len(expected_calls) == 2 and second_failure is None:
        result = await service.execute(request)
        assert result.model_id == repo.rows[("local", "second")][0].id
        assert result.content == "success"
        assert advanced[0][0:2] == (identity, "second")
        assert finished[0][1] == "SUCCEEDED"
    else:
        with pytest.raises(ExecutionError) as error:
            await service.execute(request)
        assert error.value.code == (advance_failure or second_failure or failure).code
        assert finished[0][1] == "FAILED"
        if len(expected_calls) == 1 and advance_failure is None:
            assert not advanced
    assert calls == expected_calls and claims == [identity]
    assert finished[0][3]["uncertain_tokens"] == uncertain


async def test_failover_reservation_accumulates_uncertain_attempt_and_denies_insufficient_budget(monkeypatch):
    from app.services.token_budget import TokenBudget
    async def lock(session, tenant):
        pass
    monkeypatch.setattr("app.services.token_budget.lock_tenant", lock)
    config = SimpleNamespace(max_output_tokens=None, daily_total_token_budget=150, monthly_total_token_budget=150)
    async def current(session, tenant):
        return config
    monkeypatch.setattr("app.services.token_budget.current_policy", current)
    reservation = SimpleNamespace(status="RESERVED", daily_period_id=1, monthly_period_id=2,
        estimated_input_tokens=10, reserved_output_tokens=50, reserved_total_tokens=60)
    periods = {i: SimpleNamespace(used_tokens=0, reserved_tokens=60) for i in (1, 2)}
    class Session:
        def __init__(self):
            self.calls = 0
        async def scalar(self, query):
            self.calls += 1
            return reservation
        async def get(self, model, identity):
            return periods[identity]
        async def flush(self):
            pass
    budget = TokenBudget(None, Settings(AI_ENVIRONMENT="Test"))
    request = SimpleNamespace(tenant_id=uuid4(), messages=(SimpleNamespace(content="x"*40),))
    cap = await budget.reserve_failover(Session(), uuid4(), request, 50, previous_uncertain=True, previous_output=50)
    assert cap == 50
    assert reservation.reserved_total_tokens == 131 == reservation.estimated_input_tokens + reservation.reserved_output_tokens
    assert all(p.reserved_tokens == 131 for p in periods.values())
    config.daily_total_token_budget = 140
    with pytest.raises(ExecutionError) as error:
        await budget.reserve_failover(Session(), uuid4(), request, 50, previous_uncertain=True, previous_output=50)
    assert error.value.code == ErrorCode.TOKEN_BUDGET_EXCEEDED
    assert reservation.reserved_total_tokens == 131
    cap = await budget.reserve_failover(Session(), uuid4(), request, 20, previous_uncertain=False, previous_output=50)
    assert cap == 20 and reservation.reserved_total_tokens == 131


async def test_projection_fences_stale_replay_and_immutable_policy_even_at_newer_revision(monkeypatch):
    from app.models.entitlement import AiEntitlementProjection
    from app.services.entitlement import EntitlementProjection
    now = utc_now()
    data = dict(tenant_id=uuid4(), capability_code="AI_ACCESS", is_entitled=True,
        effective_until=now + timedelta(seconds=120), source_subscription_id=uuid4(),
        source_plan_version_id=uuid4(), source_revision=10, source_evaluated_at=now,
        ai_models=[{"provider_code": "local", "model_code": "first"}])
    row = AiEntitlementProjection(**data, synced_at=now)
    class Session:
        async def scalar(self, statement):
            return row
        async def flush(self):
            pass
    @asynccontextmanager
    async def begin():
        yield Session()
    async def lock(session, tenant):
        pass
    monkeypatch.setattr("app.services.entitlement.lock_tenant", lock)
    projection = EntitlementProjection(SimpleNamespace(sessions=SimpleNamespace(begin=begin)))
    assert (await projection.ingest(EntitlementSnapshot(**data)))["status"] == "REPLAY"
    assert (await projection.ingest(EntitlementSnapshot(**{**data, "source_revision": 9, "ai_models": []})))["status"] == "STALE"
    for revision, policy in [(10, []), (11, None), (11, [])]:
        with pytest.raises(ExecutionError) as error:
            await projection.ingest(EntitlementSnapshot(**{**data, "source_revision": revision, "ai_models": policy}))
        assert error.value.code == ErrorCode.ENTITLEMENT_SOURCE_CONFLICT
    assert row.ai_models == data["ai_models"] and row.synced_at == now and row.source_revision == 10


@pytest.mark.parametrize("status,retryable,uncertain", [
    (400, False, False), (401, False, False), (403, False, False),
    (408, True, True), (429, True, False), (500, True, True), (503, True, True),
])
async def test_transport_only_marks_provider_availability_errors_for_package_failover(monkeypatch, status, retryable, uncertain):
    from app.providers.openai_compatible import OpenAiCompatibleTransport
    from app.services.model_selector import SelectedModel
    real_client = httpx.AsyncClient
    monkeypatch.setattr("app.providers.openai_compatible.httpx.AsyncClient", lambda **kwargs:
        real_client(**kwargs, transport=httpx.MockTransport(lambda request: httpx.Response(status, json={"error": "untrusted"}))))
    class Capacity:
        @asynccontextmanager
        async def hold(self):
            yield
    selection = SelectedModel(uuid4(), uuid4(), "chat", "http://localhost:11434", None, 20)
    with pytest.raises(ExecutionError) as error:
        await OpenAiCompatibleTransport(Settings(AI_ENVIRONMENT="Test"), Capacity()).complete(selection, (), None)
    assert error.value.code == ErrorCode.REJECTED
    assert error.value.provider_retryable == retryable and error.value.usage_uncertain == uncertain
    assert "untrusted" not in str(error.value)


async def test_failover_accounting_marks_estimates_and_releases_aggregate_reservation(monkeypatch):
    from app.services.token_budget import TokenBudget
    async def lock(session, tenant):
        pass
    monkeypatch.setattr("app.services.token_budget.lock_tenant", lock)
    reservation = SimpleNamespace(tenant_id=uuid4(), status="RESERVED", daily_period_id=1, monthly_period_id=2,
        reserved_total_tokens=120)
    periods = {i: SimpleNamespace(used_tokens=10, reserved_tokens=120) for i in (1, 2)}
    class Session:
        def __init__(self):
            self.calls = 0
        async def scalar(self, query):
            self.calls += 1
            return reservation.tenant_id if self.calls == 1 else reservation
        async def get(self, model, identity):
            return periods[identity]
        async def flush(self):
            pass
    await TokenBudget(None, Settings(AI_ENVIRONMENT="Test")).reconcile(Session(), uuid4(), actual_total=65, estimated=True)
    assert reservation.status == "FINALIZED" and reservation.final_accounted_tokens == 65
    assert reservation.accounting_source == "ESTIMATED_RESERVATION"
    assert all(p.used_tokens == 75 and p.reserved_tokens == 0 for p in periods.values())
