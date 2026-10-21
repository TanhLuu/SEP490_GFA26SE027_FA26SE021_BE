from contextlib import asynccontextmanager
from types import SimpleNamespace
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.providers.base import ProviderCompletion
from app.schemas.execution import ExecutionRequest, Message
from app.services.errors import ErrorCode, ExecutionError
from app.services.execution_service import ExecutionService
from app.services.model_selector import SelectedModel


@pytest.mark.parametrize("usage", [22, None])
async def test_billed_refusal_is_failed_but_never_releases_token_budget(monkeypatch, usage):
    from usage_policy_helpers import deployment_policy
    monkeypatch.setattr('app.services.usage_policy.effective_settings', deployment_policy)
    tenant, claim = uuid4(), uuid4()
    selected = SelectedModel(uuid4(), uuid4(), "chat", "https://ai.invalid", None, 50, "test", "chat")
    finalized = []
    class Session:
        async def scalar(self, query):
            return tenant if str(query).startswith("SELECT") else claim
    class Sessions:
        @asynccontextmanager
        async def __call__(self):
            yield Session()
        @asynccontextmanager
        async def begin(self):
            yield Session()
    async def entitlement(session, tenant):
        return SimpleNamespace(ai_models=[{}], ai_token_policy={})
    async def lock(session, tenant):
        pass
    class Selector:
        async def select(self, request, **kwargs):
            return selected
    class Transport:
        async def complete(self, *args, **kwargs):
            raise ExecutionError(ErrorCode.REJECTED, provider_retryable=False,
                                 usage_uncertain=False, completion=ProviderCompletion("", 15 if usage else None, 7 if usage else None, usage))
    class Secrets:
        def resolve(self, selection):
            return None
    class Service(ExecutionService):
        async def _claim(self, *args, **kwargs):
            return claim, 50
    async def reconcile(session, identity, **kwargs):
        finalized.append(kwargs)
    monkeypatch.setattr("app.services.execution_service.require_entitlement", entitlement)
    monkeypatch.setattr("app.services.execution_service.lock_tenant", lock)
    service = Service(SimpleNamespace(sessions=Sessions()), Selector(), Transport(), Secrets(), Settings(AI_ENVIRONMENT="Test"))
    monkeypatch.setattr(service.budget, "reconcile", reconcile)
    request = ExecutionRequest(tenant_id=tenant, capability="CHAT", correlation_id="test",
                               messages=(Message(role="user", content="question"),))
    with pytest.raises(ExecutionError) as failure:
        await service.execute(request)
    assert failure.value.code == ErrorCode.REJECTED
    assert finalized == [{"actual_total": usage, "estimated": False}]
    # actual_total=None makes TokenBudget charge the reserved amount, not zero.
    assert not finalized[0].get("clear_failure", False)
