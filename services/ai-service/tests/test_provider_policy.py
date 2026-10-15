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
from app.services.provider_credentials import ProviderCredentials


class ControlledRepository:
    def __init__(self):
        self.configuration = SimpleNamespace(is_enabled=True, default_model_id=uuid4(), default_provider_id=None, max_output_tokens=40)
        self.configured_model = SimpleNamespace(id=self.configuration.default_model_id, code="controlled-model", is_enabled=True, model_kind="CHAT", provider_id=uuid4(), provider_model_name="controlled-model", max_output_tokens=60)
        self.configured_provider = SimpleNamespace(id=self.configured_model.provider_id, code="controlled-provider", is_enabled=True, provider_kind="REMOTE", adapter_type="OPENAI_COMPATIBLE", base_url="https://provider.invalid")

    async def policy_model(self, provider_code, model_code):
        return self.configured_model, self.configured_provider


async def test_provider_selection_and_secret_policy_workflow(monkeypatch, caplog):
    request = ExecutionRequest(tenant_id=uuid4(), capability="test.execution", messages=[Message(role="user", content="Transient policy input")], correlation_id="policy-test", idempotency_key="policy-key", requested_max_output_tokens=100)
    baseline = ControlledRepository()
    policy = [{"provider_code": "controlled-provider", "model_code": "controlled-model"}]
    cases = [
        ("configured_model", None, None),
        ("configured_model", "is_enabled", False),
        ("configured_model", "model_kind", "EMBEDDING"),
        ("configured_provider", None, None),
        ("configured_provider", "is_enabled", False),
        ("configured_provider", "adapter_type", "UNSUPPORTED"),
        # Anthropic requires a stored key; without one the candidate is skipped.
        ("configured_provider", "adapter_type", "ANTHROPIC"),
        ("configured_provider", "base_url", "http://provider.invalid"),
    ]
    for target, attribute, value in cases:
        repository = deepcopy(baseline)
        if attribute is None: setattr(repository, target, value)
        else: setattr(getattr(repository, target), attribute, value)
        with pytest.raises(ExecutionError) as failed:
            await ModelSelector(repository, "Production").select(request, ai_models=policy, max_output_tokens=40)
        assert failed.value.code == ErrorCode.MODEL_NOT_CONFIGURED

    selector = ModelSelector(baseline, "Production")
    selection = await selector.select(request, ai_models=policy, max_output_tokens=40)
    assert selection == await selector.select(request, ai_models=policy, max_output_tokens=40)
    assert selection.model_id == baseline.configured_model.id and selection.provider_id == baseline.configured_provider.id
    assert selection.max_output_tokens == 40
    assert (await selector.select(request.model_copy(update={"requested_max_output_tokens": 20}), ai_models=policy, max_output_tokens=40)).max_output_tokens == 20
    baseline.configured_model.max_output_tokens = None
    assert (await selector.select(request.model_copy(update={"requested_max_output_tokens": None}), ai_models=policy)).max_output_tokens is None
    # An old tenant default is not an authority or fallback anymore.
    with pytest.raises(ExecutionError):
        await selector.select(request)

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

    credentials = ProviderCredentials(Settings(AI_ENVIRONMENT="Test"))
    secret_marker = "synthetic-policy-secret-" + uuid4().hex
    owner = baseline.configured_provider
    sealed, version = credentials.protect(owner.id, secret_marker)
    assert secret_marker.encode() not in sealed and version == "test-v1"
    secret = credentials.unprotect(owner.id, sealed, version)
    assert secret.get_secret_value() == secret_marker and secret_marker not in repr(secret)
    assert credentials.unprotect(owner.id, None, None) is None
    tampered = sealed[:-1] + bytes([sealed[-1] ^ 1])
    for provider_id, ciphertext, key_version in ((uuid4(), sealed, version), (owner.id, tampered, version),
            (owner.id, sealed, "missing-version"), (owner.id, sealed, None), (owner.id, b"\x01short", version)):
        with pytest.raises(ExecutionError) as unavailable: credentials.unprotect(provider_id, ciphertext, key_version)
        assert unavailable.value.code == ErrorCode.SECRET_UNAVAILABLE
        assert secret_marker not in str(unavailable.value)
    # A stored Anthropic key makes the provider selectable and travels sealed.
    owner.adapter_type, owner.credential_ciphertext, owner.credential_key_version = "ANTHROPIC", sealed, version
    anthropic_selection = await selector.select(request, ai_models=policy, max_output_tokens=40)
    assert anthropic_selection.adapter_type == "ANTHROPIC" and secret_marker not in repr(anthropic_selection)
    assert credentials.resolve(anthropic_selection).get_secret_value() == secret_marker
    monkeypatch.delenv("AI_CREDENTIAL_KEYS_JSON")
    with pytest.raises(ExecutionError) as missing_keys: ProviderCredentials(Settings(AI_ENVIRONMENT="Test")).resolve(anthropic_selection)
    assert missing_keys.value.code == ErrorCode.SECRET_UNAVAILABLE
    fingerprint = request_fingerprint(request, selection)
    assert len(fingerprint) == 64 and fingerprint == request_fingerprint(request.model_copy(update={"correlation_id":"different-correlation"}), selection)
    assert request_fingerprint(request.model_copy(update={"messages":(Message(role="user",content="Changed content"),)}), selection) != fingerprint
    assert request_fingerprint(request.model_copy(update={"idempotency_key":None}), selection) is None
    assert secret_marker not in caplog.text and "Transient policy input" not in repr(request)
