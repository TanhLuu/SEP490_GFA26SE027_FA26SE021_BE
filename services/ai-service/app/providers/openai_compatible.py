import asyncio
from contextlib import asynccontextmanager
import json
import logging
import math

import httpx
from pydantic import SecretStr

from app.core.config import Settings
from app.providers.base import AdapterDescriptor, ConnectionProbe, DeltaSink, ProviderCompletion
from app.providers.capacity import ProviderCapacity
from app.providers.endpoints import openai_endpoint
from app.schemas.execution import Message
from app.services.errors import ErrorCode, ExecutionError
from app.services.model_selector import SelectedModel


# One keep-alive connection pool per event loop, shared by every call: transports are created per execution, and a
# fresh client per call would repeat the TCP/TLS handshake to a remote provider on every question.
_POOLS: dict[tuple, httpx.AsyncClient] = {}


def _shared_client(timeout: float) -> httpx.AsyncClient:
    # The client factory is part of the key, so a replaced factory (test doubles) never reuses an earlier client.
    factory = httpx.AsyncClient
    key = (id(asyncio.get_running_loop()), timeout, id(factory))
    client = _POOLS.get(key)
    if client is None or client.is_closed:
        client = _POOLS[key] = factory(
            timeout=httpx.Timeout(timeout, connect=min(timeout, 5)),
            limits=httpx.Limits(max_connections=32, max_keepalive_connections=8, keepalive_expiry=30),
            verify=True, follow_redirects=False, trust_env=False)
    return client


@asynccontextmanager
async def _client(timeout: float, transport: httpx.AsyncBaseTransport | None):
    if transport is not None:
        # An injected transport (tests, probes) keeps a private client closed after the call.
        async with httpx.AsyncClient(timeout=httpx.Timeout(timeout, connect=min(timeout, 5)), verify=True,
                                     follow_redirects=False, trust_env=False, transport=transport) as client:
            yield client
    else:
        yield _shared_client(timeout)


class OpenAiCompatibleTransport:
    descriptor = AdapterDescriptor(
        code="OPENAI_COMPATIBLE", display_name="Tương thích OpenAI", default_base_url=None,
        requires_api_key=False, supports_structured_output=True, supports_model_list=True, supports_embeddings=True,
    )

    def __init__(self, settings: Settings, capacity: ProviderCapacity | None = None,
                 *, http_transport: httpx.AsyncBaseTransport | None = None):
        self.timeout = settings.provider_timeout_seconds
        self.capacity = capacity or ProviderCapacity(settings)
        self.http_transport = http_transport
        # HTTP-core DEBUG transcripts can include untrusted response headers.
        # Keep protocol diagnostics off even if the hosting root logger is DEBUG.
        for name in ("httpx", "httpcore"):
            logging.getLogger(name).setLevel(logging.WARNING)

    async def complete(self, selection: SelectedModel, messages: tuple[Message, ...], secret: SecretStr | None,
                       *, response_schema: dict | None = None, on_delta: DeltaSink | None = None) -> ProviderCompletion:
        payload = {"model": selection.provider_model_name, "messages": [message.model_dump() for message in messages]}
        embedding = selection.model_kind == "EMBEDDING"
        if embedding:
            payload = {"model": selection.provider_model_name, "input": [message.content for message in messages], "encoding_format": "float"}
        if selection.max_output_tokens is not None and not embedding:
            payload["max_tokens"] = selection.max_output_tokens
        if selection.temperature is not None and not embedding:
            payload["temperature"] = selection.temperature
        if response_schema is not None and not embedding:
            # Application-owned contract, never a caller-selectable format.
            # Unsupported providers fail safely; no retry without the schema.
            payload["response_format"] = {"type": "json_schema", "json_schema": {
                "name": "application_response", "strict": True, "schema": response_schema,
            }}
        headers = {"Authorization": "Bearer " + secret.get_secret_value()} if secret is not None else {}
        try:
            # Bound the whole operation as well as HTTPX's per-I/O timeouts.
            # TLS verification stays enabled. No redirects, proxy inheritance,
            # automatic retry, protocol/header/body logging or plaintext cache.
            async with self.capacity.hold(), asyncio.timeout(self.timeout):
                async with _client(self.timeout, self.http_transport) as client:
                    if on_delta is not None and not embedding and response_schema is None:
                        streamed = await self._stream_chat(client, selection, payload, headers, on_delta)
                        if streamed is not None:
                            return streamed
                    async with client.stream("POST", openai_endpoint(selection.base_url, "embeddings" if embedding else "chat/completions"), json=payload, headers=headers) as response:
                        if not 200 <= response.status_code < 300:
                            raise ExecutionError(ErrorCode.REJECTED,
                                provider_retryable=response.status_code in {408, 429} or response.status_code >= 500,
                                usage_uncertain=response.status_code == 408 or response.status_code >= 500)
                        body = bytearray()
                        async for chunk in response.aiter_bytes():
                            if len(body) + len(chunk) > 1048576:
                                raise ExecutionError(ErrorCode.INVALID_RESPONSE)
                            body.extend(chunk)
                        return self.parse_embeddings(body, len(messages)) if embedding else self.parse_response(body)
        except (httpx.TimeoutException, TimeoutError):
            raise ExecutionError(ErrorCode.TIMEOUT) from None
        except httpx.RequestError:
            raise ExecutionError(ErrorCode.UNAVAILABLE) from None

    async def _stream_chat(self, client, selection: SelectedModel, payload: dict, headers: dict,
                           on_delta: DeltaSink) -> ProviderCompletion | None:
        """Server-sent chat completion: forwards each text delta, then returns the assembled completion.

        Returns None when the endpoint refuses streaming options (HTTP 400/422 before any text), so the caller
        repeats the request without streaming; a refused request was not billed."""
        body = {**payload, "stream": True, "stream_options": {"include_usage": True}}
        async with client.stream("POST", openai_endpoint(selection.base_url, "chat/completions"), json=body, headers=headers) as response:
            if response.status_code in {400, 422}:
                return None
            if not 200 <= response.status_code < 300:
                raise ExecutionError(ErrorCode.REJECTED,
                    provider_retryable=response.status_code in {408, 429} or response.status_code >= 500,
                    usage_uncertain=response.status_code == 408 or response.status_code >= 500)
            pieces, usage, size, finish_reason = [], None, 0, None
            try:
                async for line in response.aiter_lines():
                    if not line.startswith("data:"):
                        continue
                    data = line[5:].strip()
                    if data == "[DONE]":
                        break
                    size += len(data)
                    if size > 4 * 1048576:
                        raise ValueError
                    event = json.loads(data)
                    if isinstance(event.get("usage"), dict):
                        usage = event["usage"]
                    for choice in event.get("choices") or ():
                        if choice.get('finish_reason') is not None:
                            finish_reason = choice['finish_reason']
                        piece = (choice.get("delta") or {}).get("content")
                        if isinstance(piece, str) and piece:
                            pieces.append(piece)
                            await on_delta(piece)
            except (ValueError, TypeError, AttributeError, UnicodeError):
                raise ExecutionError(ErrorCode.INVALID_RESPONSE, usage_uncertain=True) from None
        return self.parse_response(json.dumps({"choices": [{"message": {"content": "".join(pieces)}, 'finish_reason': finish_reason}], "usage": usage}).encode())

    async def probe(self, base_url: str, secret: SecretStr | None, model_name: str | None) -> ConnectionProbe:
        """Read-only /models probe: no completion, token reservation or saved credential."""
        headers = {"Authorization": "Bearer " + secret.get_secret_value()} if secret is not None else {}
        timeout = min(10, self.timeout)
        try:
            async with asyncio.timeout(timeout), httpx.AsyncClient(timeout=timeout, verify=True,
                    follow_redirects=False, trust_env=False, transport=self.http_transport) as client:
                async with client.stream("GET", openai_endpoint(base_url, "models"), headers=headers) as response:
                    if response.status_code in {401, 403}:
                        return ConnectionProbe("AI_CONNECTION_AUTH_REJECTED")
                    if response.status_code in {404, 405, 501}:
                        return ConnectionProbe("AI_CONNECTION_MODELS_UNSUPPORTED")
                    if response.status_code == 429:
                        return ConnectionProbe("AI_CONNECTION_RATE_LIMITED")
                    if not 200 <= response.status_code < 300:
                        return ConnectionProbe("AI_CONNECTION_FAILED")
                    if response.headers.get("content-type", "").split(";", 1)[0].lower() != "application/json":
                        return ConnectionProbe("AI_CONNECTION_INVALID_RESPONSE")
                    body = bytearray()
                    async for chunk in response.aiter_bytes():
                        if len(body) + len(chunk) > 1048576:
                            return ConnectionProbe("AI_CONNECTION_INVALID_RESPONSE")
                        body.extend(chunk)
            document = json.loads(body)
            rows = document.get("data") if isinstance(document, dict) else None
            if not isinstance(rows, list) or any(not isinstance(row, dict) or not isinstance(row.get("id"), str) for row in rows):
                return ConnectionProbe("AI_CONNECTION_INVALID_RESPONSE")
            if model_name is not None:
                available = any(row["id"] == model_name for row in rows)
                return ConnectionProbe("AI_CONNECTION_OK" if available else "AI_CONNECTION_MODEL_NOT_FOUND", available)
            names = tuple(sorted({row["id"] for row in rows if 0 < len(row["id"]) <= 128
                                  and not any(ord(c) < 32 for c in row["id"])}))[:200]
            return ConnectionProbe("AI_CONNECTION_OK", models=names)
        except (httpx.TimeoutException, TimeoutError):
            return ConnectionProbe("AI_CONNECTION_TIMEOUT")
        except httpx.RequestError:
            return ConnectionProbe("AI_CONNECTION_FAILED")
        except (ValueError, TypeError, UnicodeError):
            return ConnectionProbe("AI_CONNECTION_INVALID_RESPONSE")

    @staticmethod
    def parse_embeddings(body: bytes | bytearray, count: int) -> ProviderCompletion:
        try:
            document = json.loads(body)
            rows = document["data"]
            if not isinstance(rows, list) or len(rows) != count:
                raise ValueError
            vectors = [None] * count
            dimension = None
            for row in rows:
                index, vector = row["index"], row["embedding"]
                if type(index) is not int or not 0 <= index < count or vectors[index] is not None:
                    raise ValueError
                if not isinstance(vector, list) or not 1 <= len(vector) <= 8192 or any(
                    type(v) not in (int, float) or not math.isfinite(v) for v in vector):
                    raise ValueError
                if dimension is not None and len(vector) != dimension:
                    raise ValueError
                dimension = len(vector)
                if not any(vector):
                    raise ValueError
                vectors[index] = vector
            usage = document.get("usage") or {}
            tokens = usage.get("prompt_tokens")
            if tokens is not None and (type(tokens) is not int or not 0 <= tokens <= 2147483647):
                raise ValueError
            return ProviderCompletion(json.dumps(vectors, separators=(",", ":")), tokens, 0 if tokens is not None else None, tokens)
        except (ValueError, TypeError, KeyError, IndexError, AttributeError, UnicodeError, OverflowError):
            raise ExecutionError(ErrorCode.INVALID_RESPONSE) from None

    @staticmethod
    def parse_response(body: bytes | bytearray) -> ProviderCompletion:
        try:
            document = json.loads(body)
            content = document["choices"][0]["message"]["content"]
            if not isinstance(content, str) or not content.strip():
                raise ValueError
            usage = document.get("usage")
            values = []
            for name in ("prompt_tokens", "completion_tokens", "total_tokens"):
                value = usage.get(name) if usage is not None else None
                if value is not None and (type(value) is not int or not 0 <= value <= 2147483647):
                    raise ValueError
                values.append(value)
            if all(value is not None for value in values) and values[0]+values[1] != values[2]:
                # Contradictory usage is not trustworthy accounting. Preserve
                # successful content, but don't persist invented actual numbers.
                values = [None, None, None]
            reason = document['choices'][0].get('finish_reason')
            return ProviderCompletion(content, *values, finish_reason=reason if reason in {'stop', 'length', 'content_filter', 'tool_calls'} else None)
        except (ValueError, TypeError, KeyError, IndexError, AttributeError, UnicodeError, OverflowError):
            raise ExecutionError(ErrorCode.INVALID_RESPONSE) from None
