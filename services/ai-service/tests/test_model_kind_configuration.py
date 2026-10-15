"""Model roles share a provider identity without confusing execution or history.

Pure tests: no database creation, inference call or external provider access.
"""
import json
from contextlib import asynccontextmanager
from types import SimpleNamespace
from unittest.mock import AsyncMock, Mock
from uuid import uuid4

import httpx
import pytest
from sqlalchemy import UniqueConstraint
from sqlalchemy.dialects import postgresql

from app.api.dependencies.service_auth import BoundaryError
from app.core.config import Settings
from app.db.base import utc_now
from app.models import AiModel, AiProvider
from app.providers.openai_compatible import OpenAiCompatibleTransport
from app.schemas.admin import ModelBody
from app.schemas.execution import Message
from app.services.admin_configuration import AdminConfiguration
from app.services.model_selector import ModelSelector
from app.services.provider_connection import ProviderConnectionTester

SETTINGS = Settings(AI_ENVIRONMENT="Test")


def provider():
    now = utc_now()
    return AiProvider(id=uuid4(), code="local", display_name="Local", provider_kind="LOCAL",
                      adapter_type="OPENAI_COMPATIBLE", base_url="http://localhost:11434/v1",
                      is_enabled=True, created_at=now, updated_at=now)


def configuration(monkeypatch, *, existing=None, duplicate=False, historical=False, kinds=("CHAT", "EMBEDDING")):
    owner = provider()
    snapshot = SimpleNamespace(scalar=AsyncMock(return_value=owner))
    session = SimpleNamespace(scalar=AsyncMock(side_effect=[owner, existing, duplicate, historical]),
                              add=Mock(), flush=AsyncMock())

    @asynccontextmanager
    async def read():
        yield snapshot

    @asynccontextmanager
    async def transaction():
        yield session

    class Sessions:
        __call__ = staticmethod(read)
        begin = staticmethod(transaction)

    monkeypatch.setattr(ProviderConnectionTester, "model_kinds", AsyncMock(return_value=kinds))
    return AdminConfiguration(SimpleNamespace(sessions=Sessions()), SETTINGS), session, owner


def body(kind="EMBEDDING", **changes):
    return ModelBody(provider_code="local", display_name="Shared model", provider_model_name="dual",
                     model_kind=kind, is_enabled=True, **changes)


def test_schema_uniqueness_includes_function_but_keeps_provider_scoped_codes():
    unique = {c.name: tuple(col.name for col in c.columns)
              for c in AiModel.__table__.constraints if isinstance(c, UniqueConstraint)}
    assert unique["uq_ai_models_provider_identity"] == ("provider_id", "provider_model_name", "model_kind")
    assert unique["uq_ai_models_provider_code"] == ("provider_id", "code")


async def test_same_provider_name_can_be_saved_under_another_kind(monkeypatch):
    service, session, _ = configuration(monkeypatch)
    result = await service.put_model("dual-embedding", body())
    assert (result["provider_model_name"], result["model_kind"]) == ("dual", "EMBEDDING")
    duplicate_query = session.scalar.call_args_list[2].args[0]
    sql = str(duplicate_query.compile(dialect=postgresql.dialect(), compile_kwargs={"literal_binds": True}))
    assert "ai_models.model_kind = 'EMBEDDING'" in sql
    assert "ai_models.code != 'dual-embedding'" in sql
    session.add.assert_called_once()
    session.flush.assert_awaited_once()


async def test_same_kind_duplicate_has_a_specific_conflict(monkeypatch):
    service, session, _ = configuration(monkeypatch, duplicate=True)
    with pytest.raises(BoundaryError) as failure:
        await service.put_model("another-embedding", body())
    assert (failure.value.code, failure.value.status) == ("AI_ADMIN_MODEL_KIND_ALREADY_CONFIGURED", 409)
    session.add.assert_not_called()
    session.flush.assert_not_awaited()


async def test_declared_incompatible_kind_is_rejected_before_writing(monkeypatch):
    service, session, _ = configuration(monkeypatch, kinds=("CHAT",))
    with pytest.raises(BoundaryError) as failure:
        await service.put_model("dual-embedding", body())
    assert failure.value.code == "AI_ADMIN_MODEL_KIND_UNSUPPORTED"
    session.add.assert_not_called()
    session.flush.assert_not_awaited()


async def test_adapter_without_embedding_support_cannot_accept_an_embedding_configuration(monkeypatch):
    service, session, owner = configuration(monkeypatch)
    owner.adapter_type = "ANTHROPIC"
    with pytest.raises(BoundaryError) as failure:
        await service.put_model("embedding", body())
    assert failure.value.code == "AI_ADMIN_MODEL_KIND_UNSUPPORTED"
    ProviderConnectionTester.model_kinds.assert_not_awaited()
    session.flush.assert_not_awaited()


async def test_unknown_capabilities_remain_configurable_without_claiming_support(monkeypatch):
    service, session, _ = configuration(monkeypatch, kinds=None)
    assert (await service.put_model("manual", body()))["model_kind"] == "EMBEDDING"
    session.flush.assert_awaited_once()


async def test_historical_configuration_cannot_be_repurposed(monkeypatch):
    existing = AiModel(provider_model_name="dual", model_kind="CHAT", id=uuid4())
    service, session, _ = configuration(monkeypatch, existing=existing, historical=True)
    with pytest.raises(BoundaryError) as failure:
        await service.put_model("dual-chat", body())
    assert failure.value.code == "AI_ADMIN_HISTORICAL_IDENTITY_CONFLICT"
    session.flush.assert_not_awaited()
    assert existing.model_kind == "CHAT"


async def test_provider_change_during_metadata_check_does_not_save_stale_validation(monkeypatch):
    service, session, owner = configuration(monkeypatch)
    changed = provider()
    session.scalar.side_effect = [changed]
    with pytest.raises(BoundaryError) as failure:
        await service.put_model("dual-embedding", body())
    assert failure.value.code == "AI_ADMIN_CONFIGURATION_CONFLICT"
    assert changed.id != owner.id
    session.flush.assert_not_awaited()


@pytest.mark.parametrize("capabilities,kind,supported", [
    (["completion", "embedding"], "CHAT", True),
    (["completion", "embedding"], "EMBEDDING", True),
    (["completion", "tools"], "EMBEDDING", False),
    (["embedding"], "CHAT", False),
    ([], "CHAT", False),
])
async def test_ollama_test_checks_the_selected_kind_using_metadata_only(capabilities, kind, supported):
    calls = []

    def upstream(request):
        calls.append(request)
        if request.url.path == "/v1/models":
            return httpx.Response(200, json={"data": [{"id": "dual:latest"}]})
        assert request.url.path == "/api/show" and request.method == "POST"
        assert json.loads(request.content) == {"model": "dual"}
        return httpx.Response(200, json={"capabilities": capabilities, "template": "not-public"})

    tester = ProviderConnectionTester(SETTINGS, transport=httpx.MockTransport(upstream))
    result = await tester.test({"code": "local", "provider_kind": "LOCAL", "base_url": "http://localhost:11434/v1"},
                               {"code": "config", "provider_model_name": "dual", "model_kind": kind})
    assert result["success"] is supported and result["model_kind_supported"] is supported
    assert result["model_available"] is True  # Native metadata resolves the :latest alias.
    assert result["code"] == ("AI_CONNECTION_OK" if supported else "AI_CONNECTION_MODEL_KIND_UNSUPPORTED")
    assert len(calls) == 2 and "not-public" not in str(result)


@pytest.mark.parametrize("status,payload", [(404, {}), (200, {}), (200, {"capabilities": "invalid"}), (302, {})])
async def test_missing_capability_metadata_never_reports_verified_kind(status, payload):
    def upstream(request):
        return (httpx.Response(200, json={"data": [{"id": "dual"}]}) if request.method == "GET"
                else httpx.Response(status, json=payload, headers={"Location": "https://untrusted.invalid"}))
    result = await ProviderConnectionTester(SETTINGS, transport=httpx.MockTransport(upstream)).test(
        {"code": "local", "provider_kind": "LOCAL", "base_url": "http://localhost:11434"},
        {"code": "config", "provider_model_name": "dual", "model_kind": "EMBEDDING"})
    assert result["success"] and result["model_kind_supported"] is None


async def test_non_ollama_paths_and_remote_endpoints_are_not_probed_as_ollama():
    transport = httpx.MockTransport(lambda request: pytest.fail("Unexpected metadata request"))
    tester = ProviderConnectionTester(SETTINGS, transport=transport)
    for kind, root in (("REMOTE", "https://remote.invalid/v1"), ("LOCAL", "http://localhost/proxy/v1")):
        assert await tester.model_kinds({"code": "p", "base_url": root, "provider_kind": kind}, "dual") is None


async def test_same_physical_model_routes_each_role_to_its_own_execution_endpoint():
    owner = provider()
    rows = {kind: AiModel(id=uuid4(), code=kind.lower(), provider_id=owner.id, provider_model_name="dual",
                         model_kind=kind, is_enabled=True, max_output_tokens=64) for kind in ("CHAT", "EMBEDDING")}

    class Repository:
        async def policy_model(self, provider_code, code):
            return rows[code.upper()], owner

    policy = [{"provider_code": owner.code, "model_code": k.lower()} for k in rows]
    paths = []

    def upstream(request):
        paths.append(request.url.path)
        payload = json.loads(request.content)
        assert payload["model"] == "dual"
        if request.url.path == "/v1/embeddings":
            assert "messages" not in payload
            return httpx.Response(200, json={"data": [{"index": 0, "embedding": [1, 0]}]})
        assert "input" not in payload
        return httpx.Response(200, json={"choices": [{"message": {"content": "ok"}}]})

    transport = OpenAiCompatibleTransport(SETTINGS, http_transport=httpx.MockTransport(upstream))
    for kind, capability in (("CHAT", "assistant.grounded"), ("EMBEDDING", "embedding.generate")):
        selected = await ModelSelector(Repository(), "Test").select(
            SimpleNamespace(capability=capability, requested_max_output_tokens=32), ai_models=policy)
        assert selected.model_id == rows[kind].id and selected.model_kind == kind
        await transport.complete(selected, (Message(role="user", content="test"),), None)
    assert paths == ["/v1/chat/completions", "/v1/embeddings"]
