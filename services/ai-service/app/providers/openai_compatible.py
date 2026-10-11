import asyncio
import json
import logging

import httpx
from pydantic import SecretStr

from app.core.config import Settings
from app.providers.base import ProviderCompletion
from app.providers.capacity import ProviderCapacity
from app.providers.endpoints import openai_endpoint
from app.schemas.execution import Message
from app.services.errors import ErrorCode, ExecutionError
from app.services.model_selector import SelectedModel


class OpenAiCompatibleTransport:
    def __init__(self, settings: Settings, capacity: ProviderCapacity | None = None):
        self.timeout = settings.provider_timeout_seconds
        self.capacity = capacity or ProviderCapacity(settings)
        # HTTP-core DEBUG transcripts can include untrusted response headers.
        # Keep protocol diagnostics off even if the hosting root logger is DEBUG.
        for name in ("httpx", "httpcore"):
            logging.getLogger(name).setLevel(logging.WARNING)

    async def complete(self, selection: SelectedModel, messages: tuple[Message, ...], secret: SecretStr | None,
                       *, response_schema: dict | None = None) -> ProviderCompletion:
        payload = {"model": selection.provider_model_name, "messages": [message.model_dump() for message in messages]}
        if selection.max_output_tokens is not None:
            payload["max_tokens"] = selection.max_output_tokens
        if response_schema is not None:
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
                async with httpx.AsyncClient(
                    timeout=httpx.Timeout(self.timeout, connect=min(self.timeout, 5)),
                    verify=True, follow_redirects=False, trust_env=False,
                ) as client:
                    async with client.stream("POST", openai_endpoint(selection.base_url, "chat/completions"), json=payload, headers=headers) as response:
                        if not 200 <= response.status_code < 300:
                            raise ExecutionError(ErrorCode.REJECTED,
                                provider_retryable=response.status_code in {401, 403, 408, 429} or response.status_code >= 500,
                                usage_uncertain=response.status_code == 408 or response.status_code >= 500)
                        body = bytearray()
                        async for chunk in response.aiter_bytes():
                            if len(body) + len(chunk) > 1048576:
                                raise ExecutionError(ErrorCode.INVALID_RESPONSE)
                            body.extend(chunk)
                        return self.parse_response(body)
        except (httpx.TimeoutException, TimeoutError):
            raise ExecutionError(ErrorCode.TIMEOUT) from None
        except httpx.RequestError:
            raise ExecutionError(ErrorCode.UNAVAILABLE) from None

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
            return ProviderCompletion(content, *values)
        except (ValueError, TypeError, KeyError, IndexError, AttributeError, UnicodeError):
            raise ExecutionError(ErrorCode.INVALID_RESPONSE) from None
