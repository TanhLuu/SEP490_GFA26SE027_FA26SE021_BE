import asyncio
import logging

import anthropic
import httpx2
from pydantic import SecretStr

from app.core.config import Settings
from app.providers.base import AdapterDescriptor, ConnectionProbe, DeltaSink, ProviderCompletion
from app.providers.capacity import ProviderCapacity
from app.schemas.execution import Message
from app.services.errors import ErrorCode, ExecutionError
from app.services.model_selector import SelectedModel

# The Messages API requires an explicit output ceiling; used only when neither
# the model row nor the package policy supplies one.
DEFAULT_MAX_OUTPUT_TOKENS = 16000
MAX_TOKEN_VALUE = 2147483647


class AnthropicMessagesTransport:
    descriptor = AdapterDescriptor(
        code="ANTHROPIC", display_name="Anthropic", default_base_url="https://api.anthropic.com",
        requires_api_key=True, supports_structured_output=True, supports_model_list=True,
    )

    def __init__(self, settings: Settings, capacity: ProviderCapacity | None = None,
                 *, http_transport: httpx2.AsyncBaseTransport | None = None):
        self.timeout = settings.provider_timeout_seconds
        self.capacity = capacity or ProviderCapacity(settings)
        self.http_transport = http_transport
        for name in ("anthropic", "httpx2", "httpcore2"):
            logging.getLogger(name).setLevel(logging.WARNING)

    def _client(self, base_url: str, secret: SecretStr, timeout: float) -> anthropic.AsyncAnthropic:
        # The execution service owns failover and token accounting, so the SDK
        # must never silently repeat a possibly billed request (max_retries=0).
        # TLS verification stays enabled; no redirects or proxy inheritance.
        http_client = httpx2.AsyncClient(
            timeout=httpx2.Timeout(timeout, connect=min(timeout, 5)), verify=True,
            follow_redirects=False, trust_env=False, transport=self.http_transport,
        )
        return anthropic.AsyncAnthropic(api_key=secret.get_secret_value(), base_url=base_url,
                                        timeout=timeout, max_retries=0, http_client=http_client)

    async def complete(self, selection: SelectedModel, messages: tuple[Message, ...], secret: SecretStr | None,
                       *, response_schema: dict | None = None, on_delta: DeltaSink | None = None) -> ProviderCompletion:
        if secret is None:
            raise ExecutionError(ErrorCode.SECRET_UNAVAILABLE, provider_retryable=False, usage_uncertain=False)
        system = "\n\n".join(message.content for message in messages if message.role == "system")
        request = {
            "model": selection.provider_model_name,
            "max_tokens": selection.max_output_tokens or DEFAULT_MAX_OUTPUT_TOKENS,
            "messages": [{"role": message.role, "content": message.content}
                         for message in messages if message.role in ("user", "assistant")],
        }
        if system:
            request["system"] = system
        if selection.temperature is not None:
            request["temperature"] = selection.temperature
        if response_schema is not None:
            # Application-owned contract, never a caller-selectable format.
            request["output_config"] = {"format": {"type": "json_schema", "schema": response_schema}}
        try:
            async with self.capacity.hold(), asyncio.timeout(self.timeout):
                async with self._client(selection.base_url, secret, self.timeout) as client:
                    if on_delta is not None and response_schema is None:
                        # Same request, delivered as server-sent events; the final message keeps usage/stop reason.
                        async with client.messages.stream(**request) as stream:
                            async for piece in stream.text_stream:
                                if piece:
                                    await on_delta(piece)
                            result = await stream.get_final_message()
                    else:
                        result = await client.messages.create(**request)
        except (anthropic.APITimeoutError, TimeoutError):
            raise ExecutionError(ErrorCode.TIMEOUT) from None
        except anthropic.APIStatusError as failure:
            status = failure.status_code
            raise ExecutionError(ErrorCode.REJECTED,
                provider_retryable=status in {408, 429} or status >= 500,
                usage_uncertain=status == 408 or status >= 500) from None
        except anthropic.APIConnectionError:
            raise ExecutionError(ErrorCode.UNAVAILABLE) from None
        except anthropic.AnthropicError:
            raise ExecutionError(ErrorCode.INVALID_RESPONSE) from None
        return self.parse_message(result)

    @staticmethod
    def parse_message(message) -> ProviderCompletion:
        # An HTTP 200 refusal/truncation can still be billed. Carry only usage,
        # never rejected/partial provider text, into execution finalization.
        consumed = AnthropicMessagesTransport.parse_usage(message)
        stop_reason = getattr(message, "stop_reason", None)
        if stop_reason == "refusal":
            # A policy decline is final for this request; no model failover.
            raise ExecutionError(ErrorCode.REJECTED, provider_retryable=False, usage_uncertain=False, completion=consumed)
        if stop_reason == "max_tokens":
            raise ExecutionError(ErrorCode.OUTPUT_TRUNCATED, provider_retryable=False, usage_uncertain=False, completion=consumed)
        try:
            # Thinking blocks (always present on some models) are never returned.
            content = "".join(block.text for block in message.content if getattr(block, "type", None) == "text")
            if not content.strip():
                raise ValueError
            return ProviderCompletion(content, consumed.input_tokens, consumed.output_tokens, consumed.total_tokens)
        except (ValueError, TypeError, AttributeError):
            raise ExecutionError(ErrorCode.INVALID_RESPONSE, provider_retryable=False, usage_uncertain=False, completion=consumed) from None

    @staticmethod
    def parse_usage(message) -> ProviderCompletion:
        try:
            usage = message.usage
            parts = [usage.input_tokens, getattr(usage, "cache_creation_input_tokens", None) or 0,
                     getattr(usage, "cache_read_input_tokens", None) or 0, usage.output_tokens]
            if any(type(value) is not int or not 0 <= value <= MAX_TOKEN_VALUE for value in parts):
                return ProviderCompletion("")
            input_tokens = parts[0] + parts[1] + parts[2]
            total = input_tokens + parts[3]
            if total > MAX_TOKEN_VALUE:
                return ProviderCompletion("")
            return ProviderCompletion("", input_tokens, parts[3], total)
        except (ValueError, TypeError, AttributeError):
            return ProviderCompletion("")

    async def probe(self, base_url: str, secret: SecretStr | None, model_name: str | None) -> ConnectionProbe:
        """Read-only Models API probe: no completion or token reservation."""
        if secret is None:
            return ConnectionProbe("AI_CONNECTION_AUTH_REJECTED")
        timeout = min(10, self.timeout)
        try:
            async with asyncio.timeout(timeout), self._client(base_url, secret, timeout) as client:
                if model_name is not None:
                    await client.models.retrieve(model_name)
                    return ConnectionProbe("AI_CONNECTION_OK", True)
                page = await client.models.list(limit=100)
                names = tuple(sorted({row.id for row in page.data if 0 < len(row.id) <= 128
                                      and not any(ord(c) < 32 for c in row.id)}))[:100]
                return ConnectionProbe("AI_CONNECTION_OK", models=names)
        except (anthropic.APITimeoutError, TimeoutError):
            return ConnectionProbe("AI_CONNECTION_TIMEOUT")
        except (anthropic.AuthenticationError, anthropic.PermissionDeniedError):
            return ConnectionProbe("AI_CONNECTION_AUTH_REJECTED")
        except anthropic.NotFoundError:
            if model_name is not None:
                return ConnectionProbe("AI_CONNECTION_MODEL_NOT_FOUND", False)
            return ConnectionProbe("AI_CONNECTION_MODELS_UNSUPPORTED")
        except anthropic.RateLimitError:
            return ConnectionProbe("AI_CONNECTION_RATE_LIMITED")
        except anthropic.APIStatusError:
            return ConnectionProbe("AI_CONNECTION_FAILED")
        except anthropic.APIConnectionError:
            return ConnectionProbe("AI_CONNECTION_FAILED")
        except anthropic.AnthropicError:
            return ConnectionProbe("AI_CONNECTION_INVALID_RESPONSE")
