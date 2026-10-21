import json
from contextlib import asynccontextmanager
from uuid import uuid4

import httpx2
import pytest
from pydantic import SecretStr

from app.core.config import Settings
from app.providers.anthropic_messages import AnthropicMessagesTransport
from app.providers.registry import AdapterRegistry, list_descriptors
from app.schemas.execution import Message
from app.services.errors import ErrorCode, ExecutionError
from app.services.model_selector import SelectedModel

KEY = SecretStr("synthetic-anthropic-key-" + uuid4().hex)


class Capacity:
    @asynccontextmanager
    async def hold(self):
        yield


def selection(max_output_tokens=50):
    return SelectedModel(uuid4(), uuid4(), "claude-sonnet-5-5", "https://api.anthropic.invalid", b"sealed",
                         max_output_tokens, "anthropic", "sonnet", adapter_type="ANTHROPIC")


def transport(handler):
    return AnthropicMessagesTransport(Settings(AI_ENVIRONMENT="Test"), Capacity(), http_transport=httpx2.MockTransport(handler))


def message(content, stop_reason="end_turn", usage=None):
    return {"id": "msg_test", "type": "message", "role": "assistant", "model": "claude-sonnet-5-5",
            "content": content, "stop_reason": stop_reason, "stop_sequence": None,
            "usage": usage or {"input_tokens": 12, "output_tokens": 7, "cache_creation_input_tokens": 0, "cache_read_input_tokens": 3}}


async def test_complete_maps_messages_schema_and_usage_without_leaking_key():
    seen = []

    def handler(request):
        seen.append(request)
        return httpx2.Response(200, json=message([
            {"type": "thinking", "thinking": "", "signature": "sig"},
            {"type": "text", "text": "{\"ok\":"}, {"type": "text", "text": "true}"},
        ]))
    schema = {"type": "object", "properties": {"ok": {"type": "boolean"}}, "required": ["ok"], "additionalProperties": False}
    messages = (Message(role="system", content="Rules"), Message(role="user", content="Question"),
                Message(role="assistant", content="Earlier"), Message(role="user", content="Follow-up"))
    completion = await transport(handler).complete(selection(), messages, KEY, response_schema=schema)

    assert completion.content == "{\"ok\":true}"
    assert (completion.input_tokens, completion.output_tokens, completion.total_tokens) == (15, 7, 22)
    request = seen[0]
    assert request.url.path == "/v1/messages" and request.headers["x-api-key"] == KEY.get_secret_value()
    assert request.headers.get("anthropic-version")
    body = json.loads(request.content)
    assert body["model"] == "claude-sonnet-5-5" and body["max_tokens"] == 50 and body["system"] == "Rules"
    assert [m["role"] for m in body["messages"]] == ["user", "assistant", "user"]
    assert body["output_config"] == {"format": {"type": "json_schema", "schema": schema}}
    assert "temperature" not in body and "tool_choice" not in body


async def test_complete_requires_key_and_defaults_output_ceiling():
    bodies = []

    def handler(request):
        bodies.append(json.loads(request.content))
        return httpx2.Response(200, json=message([{"type": "text", "text": "answer"}]))
    with pytest.raises(ExecutionError) as missing:
        await transport(handler).complete(selection(), (Message(role="user", content="Hi"),), None)
    assert missing.value.code == ErrorCode.SECRET_UNAVAILABLE and not bodies
    await transport(handler).complete(selection(None), (Message(role="user", content="Hi"),), KEY)
    assert bodies[0]["max_tokens"] == 16000 and "system" not in bodies[0] and "output_config" not in bodies[0]


@pytest.mark.parametrize("stop_reason,code", [("refusal", ErrorCode.REJECTED), ("max_tokens", ErrorCode.OUTPUT_TRUNCATED)])
async def test_refusal_and_truncation_are_final_failures(stop_reason, code):
    handler = lambda request: httpx2.Response(200, json=message([{"type": "text", "text": "partial"}], stop_reason))
    with pytest.raises(ExecutionError) as failure:
        await transport(handler).complete(selection(), (Message(role="user", content="Hi"),), KEY)
    assert failure.value.code == code and failure.value.provider_retryable is False
    assert failure.value.completion.content == ""
    assert (failure.value.completion.input_tokens, failure.value.completion.output_tokens,
            failure.value.completion.total_tokens) == (15, 7, 22)


@pytest.mark.parametrize("usage", [{"input_tokens": -1, "output_tokens": 7}, {"input_tokens": 12, "output_tokens": None}])
def test_refusal_with_invalid_usage_retains_a_consumed_completion_for_conservative_accounting(usage):
    from types import SimpleNamespace
    with pytest.raises(ExecutionError) as failure:
        AnthropicMessagesTransport.parse_message(SimpleNamespace(stop_reason="refusal", usage=SimpleNamespace(**usage)))
    assert failure.value.completion is not None
    assert failure.value.completion.total_tokens is None


async def test_empty_text_is_invalid_response():
    handler = lambda request: httpx2.Response(200, json=message([{"type": "thinking", "thinking": "", "signature": "s"}]))
    with pytest.raises(ExecutionError) as failure:
        await transport(handler).complete(selection(), (Message(role="user", content="Hi"),), KEY)
    assert failure.value.code == ErrorCode.INVALID_RESPONSE


@pytest.mark.parametrize("status,retryable,uncertain", [
    (400, False, False), (401, False, False), (403, False, False),
    (408, True, True), (429, True, False), (500, True, True), (529, True, True),
])
async def test_http_failures_mark_package_failover(status, retryable, uncertain):
    handler = lambda request: httpx2.Response(status, json={"type": "error", "error": {"type": "api_error", "message": "untrusted"}})
    with pytest.raises(ExecutionError) as failure:
        await transport(handler).complete(selection(), (Message(role="user", content="Hi"),), KEY)
    assert failure.value.code == ErrorCode.REJECTED
    assert failure.value.provider_retryable == retryable and failure.value.usage_uncertain == uncertain
    assert "untrusted" not in str(failure.value) and KEY.get_secret_value() not in str(failure.value)


async def test_connection_errors_are_unavailable():
    def handler(request):
        raise httpx2.ConnectError("refused", request=request)
    with pytest.raises(ExecutionError) as failure:
        await transport(handler).complete(selection(), (Message(role="user", content="Hi"),), KEY)
    assert failure.value.code == ErrorCode.UNAVAILABLE


@pytest.mark.parametrize("status,model,code,available", [
    (200, "claude-sonnet-5-5", "AI_CONNECTION_OK", True),
    (200, None, "AI_CONNECTION_OK", None),
    (404, "missing-model", "AI_CONNECTION_MODEL_NOT_FOUND", False),
    (401, "claude-sonnet-5-5", "AI_CONNECTION_AUTH_REJECTED", None),
    (429, None, "AI_CONNECTION_RATE_LIMITED", None),
    (500, None, "AI_CONNECTION_FAILED", None),
])
async def test_probe_uses_models_api_only(status, model, code, available):
    paths = []

    def handler(request):
        paths.append((request.method, request.url.path))
        if status != 200:
            return httpx2.Response(status, json={"type": "error", "error": {"type": "error", "message": "untrusted"}})
        if model is None:
            return httpx2.Response(200, json={"data": [{"id": "claude-sonnet-5-5", "type": "model", "display_name": "Sonnet",
                                                        "created_at": "2026-01-01T00:00:00Z"}], "has_more": False,
                                              "first_id": "claude-sonnet-5-5", "last_id": "claude-sonnet-5-5"})
        return httpx2.Response(200, json={"id": model, "type": "model", "display_name": "Sonnet", "created_at": "2026-01-01T00:00:00Z"})
    probe = await transport(handler).probe("https://api.anthropic.invalid", KEY, model)
    assert probe.code == code and probe.model_available == available and probe.success == (code == "AI_CONNECTION_OK")
    assert all(method == "GET" and path.startswith("/v1/models") for method, path in paths)


async def test_probe_without_key_never_calls_provider():
    calls = []
    probe = await transport(lambda request: calls.append(request)).probe("https://api.anthropic.invalid", None, None)
    assert probe.code == "AI_CONNECTION_AUTH_REJECTED" and not calls


def test_registry_lists_protocols_and_rejects_unknown_codes():
    codes = {item["code"]: item for item in list_descriptors()}
    assert codes["OPENAI_COMPATIBLE"]["requires_api_key"] is False
    assert codes["ANTHROPIC"]["requires_api_key"] is True and codes["ANTHROPIC"]["default_base_url"] == "https://api.anthropic.com"
    registry = AdapterRegistry(Settings(AI_ENVIRONMENT="Test"), Capacity())
    assert isinstance(registry.get("ANTHROPIC"), AnthropicMessagesTransport)
    with pytest.raises(ExecutionError) as unknown:
        registry.get("UNKNOWN")
    assert unknown.value.code == ErrorCode.UNSUPPORTED_ADAPTER
