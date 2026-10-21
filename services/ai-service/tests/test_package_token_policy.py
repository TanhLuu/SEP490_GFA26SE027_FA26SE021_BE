from contextlib import asynccontextmanager
from datetime import timedelta
from types import SimpleNamespace
from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.core.config import Settings
from app.db.base import utc_now
from app.schemas.entitlement import EntitlementSnapshot, PackageTokenPolicy
from app.services.errors import ErrorCode, ExecutionError
from app.services.model_selector import ModelSelector
from app.services.token_budget import TokenBudget
from app.services.package_policy import token_policy


async def test_package_selection_works_without_any_tenant_configuration():
    model = SimpleNamespace(id=uuid4(), code="chat", is_enabled=True, model_kind="CHAT",
                            provider_model_name="chat", max_output_tokens=500)
    owner = SimpleNamespace(id=uuid4(), code="local", is_enabled=True, provider_kind="LOCAL",
        adapter_type="OPENAI_COMPATIBLE", base_url="http://localhost:11434")
    class Repository:
        async def tenant_configuration(self, tenant):
            raise AssertionError("Legacy tenant configuration must never be read")
        async def policy_model(self, provider, model):
            return globals_model, owner
    globals_model = model
    request = SimpleNamespace(tenant_id=uuid4(), requested_max_output_tokens=400)
    selected = await ModelSelector(Repository(), "Test").select(request,
        ai_models=[dict(provider_code="local", model_code="chat")], max_output_tokens=100)
    assert selected.max_output_tokens == 100 and selected.model_id == model.id
    with pytest.raises(ExecutionError):
        await ModelSelector(Repository(), "Test").select(request)


def test_missing_package_policy_is_denied_and_zero_budget_is_explicit():
    with pytest.raises(ExecutionError):
        token_policy(SimpleNamespace(ai_models=[], ai_token_policy=None))
    assert PackageTokenPolicy(daily_total_token_budget=0).daily_total_token_budget == 0
    for invalid in (-1, True, "100", 9007199254740992):
        with pytest.raises(ValidationError):
            PackageTokenPolicy(daily_total_token_budget=invalid)
    with pytest.raises(ValidationError):
        PackageTokenPolicy(max_output_tokens=2147483648)


async def test_reservation_enforces_package_limit_and_admission_output_cap(monkeypatch):
    async def lock(session, tenant):
        pass
    monkeypatch.setattr("app.services.token_budget.lock_tenant", lock)
    config = PackageTokenPolicy(max_output_tokens=20, daily_total_token_budget=60, monthly_total_token_budget=100)
    async def policy(session, tenant):
        return config
    monkeypatch.setattr("app.services.token_budget.current_policy", policy)
    periods = [SimpleNamespace(id=1, used_tokens=10, reserved_tokens=5),
               SimpleNamespace(id=2, used_tokens=10, reserved_tokens=5)]
    class Session:
        def __init__(self):
            self.calls = 0
            self.added = []
        async def scalar(self, query):
            row = periods[self.calls]
            self.calls += 1
            return row
        def add(self, row):
            self.added.append(row)
        async def flush(self):
            pass
    request = SimpleNamespace(tenant_id=uuid4(), messages=[SimpleNamespace(content="x" * 40)])
    session = Session()
    assert await TokenBudget(None, Settings(AI_ENVIRONMENT="Test")).reserve(session, uuid4(), request, 100) == 20
    assert session.added[0].reserved_total_tokens == 41
    assert [p.reserved_tokens for p in periods] == [46, 46]
    config = PackageTokenPolicy(max_output_tokens=20, daily_total_token_budget=0)
    with pytest.raises(ExecutionError) as error:
        await TokenBudget(None, Settings(AI_ENVIRONMENT="Test")).reserve(Session(), uuid4(), request, 100)
    assert error.value.code == ErrorCode.TOKEN_BUDGET_EXCEEDED
    assert [p.reserved_tokens for p in periods] == [46, 46]


async def test_expired_projection_stats_are_read_only_and_tenant_scoped():
    tenant = uuid4()
    statements = []
    projection = SimpleNamespace(ai_token_policy={"daily_total_token_budget": 100,
        "monthly_total_token_budget": 1000}, effective_until=utc_now()-timedelta(days=1))
    class Session:
        async def get(self, entity, identity):
            assert identity == (tenant, "AI_ACCESS")
            return projection
        async def scalar(self, statement):
            statements.append(statement)
            if "ai_token_usage_periods" in str(statement):
                return SimpleNamespace(used_tokens=23, reserved_tokens=7)
            return 80
        async def execute(self, statement):
            statements.append(statement)
            if 'anon_1' in str(statement):
                return SimpleNamespace(all=lambda: [('assistant.grounded', 2, 0, 0, 0, 1, 20, 10, 500, 2)])
            return SimpleNamespace(all=lambda: [("local", "chat", "Chat", 2, 1, 1, 20, 10, 30)])
    @asynccontextmanager
    async def sessions():
        yield Session()
    usage = await TokenBudget(SimpleNamespace(sessions=sessions), Settings(AI_ENVIRONMENT="Test")).usage(tenant)
    assert usage["daily"]["remaining_tokens"] == 70
    assert usage["models"][0]["total_tokens"] == 30
    assert usage["accounted_tokens_all_time"] == 80
    # No INSERT/UPDATE or schema write, including when the entitlement has expired.
    assert all(str(s).startswith("SELECT") for s in statements)
    assert all(tenant in s.compile().params.values() for s in statements)


async def test_newer_revision_cannot_replace_purchased_token_policy(monkeypatch):
    from app.models.entitlement import AiEntitlementProjection
    from app.services.entitlement import EntitlementProjection
    now = utc_now()
    data = dict(tenant_id=uuid4(), capability_code="AI_ACCESS", is_entitled=True,
        source_revision=2, source_evaluated_at=now, effective_until=now+timedelta(seconds=120),
        source_subscription_id=uuid4(), source_plan_version_id=uuid4(),
        ai_models=[dict(provider_code="local", model_code="chat")], ai_token_policy=PackageTokenPolicy(daily_total_token_budget=100).model_dump())
    row = AiEntitlementProjection(**data)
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
    with pytest.raises(ExecutionError) as error:
        await projection.ingest(EntitlementSnapshot(**{**data, "source_revision": 3, "ai_token_policy": {}}))
    assert error.value.code == ErrorCode.ENTITLEMENT_SOURCE_CONFLICT
    assert row.ai_token_policy["daily_total_token_budget"] == 100
