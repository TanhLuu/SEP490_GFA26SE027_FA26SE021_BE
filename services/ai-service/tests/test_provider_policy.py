from copy import deepcopy
from types import SimpleNamespace
from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.core.config import Settings
from app.schemas.execution import ExecutionRequest, Message
from app.services.errors import ErrorCode, ExecutionError
from app.services.execution_service import request_fingerprint
from app.services.model_selector import ModelSelector, validate_base_url
from app.services.secret_resolver import EnvironmentSecretResolver


class ControlledRepository:
    def __init__(self):
        self.configuration = SimpleNamespace(is_enabled=True, default_model_id=uuid4(), default_provider_id=None, max_output_tokens=40)
        self.configured_model = SimpleNamespace(id=self.configuration.default_model_id, is_enabled=True, model_kind="CHAT", provider_id=uuid4(), provider_model_name="controlled-model", max_output_tokens=60)
        self.configured_provider = SimpleNamespace(id=self.configured_model.provider_id, is_enabled=True, provider_kind="REMOTE", adapter_type="OPENAI_COMPATIBLE", base_url="https://provider.invalid", secret_reference="env://AI_POLICY_TEST_SECRET")

    async def tenant_configuration(self, tenant_id): return self.configuration
    async def model(self, model_id): return self.configured_model
    async def provider(self, provider_id): return self.configured_provider


async def test_provider_selection_and_secret_policy_workflow(monkeypatch, caplog):
    request = ExecutionRequest(tenant_id=uuid4(), capability="test.execution", messages=[Message(role="user", content="Transient policy input")], correlation_id="policy-test", idempotency_key="policy-key", requested_max_output_tokens=100)
    baseline = ControlledRepository()
    cases = [
        ("configuration", None, None, ErrorCode.TENANT_NOT_CONFIGURED),
        ("configuration", "is_enabled", False, ErrorCode.TENANT_DISABLED),
        ("configuration", "default_model_id", None, ErrorCode.MODEL_NOT_CONFIGURED),
        ("configured_model", None, None, ErrorCode.MODEL_NOT_CONFIGURED),
        ("configured_model", "is_enabled", False, ErrorCode.MODEL_DISABLED),
        ("configured_model", "model_kind", "EMBEDDING", ErrorCode.MODEL_UNSUPPORTED_KIND),
        ("configured_provider", None, None, ErrorCode.CONFIGURATION_INVALID),
        ("configured_provider", "is_enabled", False, ErrorCode.PROVIDER_DISABLED),
        ("configured_provider", "adapter_type", "UNSUPPORTED", ErrorCode.UNSUPPORTED_ADAPTER),
        ("configured_provider", "base_url", "http://provider.invalid", ErrorCode.CONFIGURATION_INVALID),
        ("configuration", "default_provider_id", uuid4(), ErrorCode.CONFIGURATION_INVALID),
    ]
    for target, attribute, value, expected in cases:
        repository = deepcopy(baseline)
        if attribute is None: setattr(repository, target, value)
        else: setattr(getattr(repository, target), attribute, value)
        with pytest.raises(ExecutionError) as failed:
            await ModelSelector(repository, "Production").select(request)
        assert failed.value.code == expected and str(failed.value) == expected.value

    selector = ModelSelector(baseline, "Production")
    selection = await selector.select(request)
    assert selection == await selector.select(request)
    assert selection.model_id == baseline.configured_model.id and selection.provider_id == baseline.configured_provider.id
    assert selection.max_output_tokens == 40
    assert (await selector.select(request.model_copy(update={"requested_max_output_tokens": 20}))).max_output_tokens == 20
    baseline.configuration.max_output_tokens = baseline.configured_model.max_output_tokens = None
    assert (await selector.select(request.model_copy(update={"requested_max_output_tokens": None}))).max_output_tokens is None

    for override in ("provider_id", "model_id", "base_url", "api_key", "headers", "adapter_type"):
        with pytest.raises(ValidationError):
            ExecutionRequest(**request.model_dump(), **{override: "caller-override"})
    for bad_messages in ([{"role":"tool","content":"unsupported"}], [{"role":"user","content":"  "}]):
        with pytest.raises(ValidationError): ExecutionRequest(**{**request.model_dump(), "messages":bad_messages})
    for invalid_url in ("http://provider.invalid", "https://user:password@provider.invalid", "https://provider.invalid?secret=value", "file:///local", "https://provider.invalid#fragment"):
        with pytest.raises(ExecutionError): validate_base_url(invalid_url, "REMOTE", "Production")
    assert validate_base_url("http://localhost:1234", "REMOTE", "Test") == "http://localhost:1234"
    assert validate_base_url("http://127.0.0.1:1234", "LOCAL", "Production") == "http://127.0.0.1:1234"
    with pytest.raises(ExecutionError): validate_base_url("http://provider.invalid", "REMOTE", "Test")
    for timeout in (0, 121, float("inf")):
        with pytest.raises(ValidationError): Settings(AI_PROVIDER_TIMEOUT_SECONDS=timeout)

    resolver = EnvironmentSecretResolver()
    secret_marker = "synthetic-policy-secret-" + uuid4().hex
    monkeypatch.setenv("AI_POLICY_TEST_SECRET", secret_marker)
    secret = resolver.resolve("env://AI_POLICY_TEST_SECRET")
    assert secret.get_secret_value() == secret_marker and secret_marker not in repr(secret)
    monkeypatch.setenv("AI_POLICY_TEST_SECRET", secret_marker + "-replacement")
    assert resolver.resolve("env://AI_POLICY_TEST_SECRET").get_secret_value().endswith("-replacement")
    assert resolver.resolve(None) is None
    for invalid_reference in ("env://AI_POLICY_MISSING_SECRET", "env://INVALID-NAME", "env://NAME/path", "secret://development/not-configured", ""):
        monkeypatch.delenv("AI_POLICY_MISSING_SECRET", raising=False)
        with pytest.raises(ExecutionError) as unavailable: resolver.resolve(invalid_reference)
        assert unavailable.value.code == ErrorCode.SECRET_UNAVAILABLE
        assert secret_marker not in str(unavailable.value)
    monkeypatch.setenv("AI_POLICY_TEST_SECRET", "unsafe\r\nheader")
    with pytest.raises(ExecutionError): resolver.resolve("env://AI_POLICY_TEST_SECRET")
    fingerprint = request_fingerprint(request, selection)
    assert len(fingerprint) == 64 and fingerprint == request_fingerprint(request.model_copy(update={"correlation_id":"different-correlation"}), selection)
    assert request_fingerprint(request.model_copy(update={"messages":(Message(role="user",content="Changed content"),)}), selection) != fingerprint
    assert request_fingerprint(request.model_copy(update={"idempotency_key":None}), selection) is None
    assert secret_marker not in caplog.text and "Transient policy input" not in repr(request)
