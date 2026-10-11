import asyncio
import json
import logging

import httpx

from app.db.base import utc_now
from app.providers.endpoints import openai_endpoint
from app.services.errors import ExecutionError
from app.services.model_selector import validate_base_url
from app.services.secret_resolver import EnvironmentSecretResolver


class ProviderConnectionTester:
    """Read-only /models probe: no completion, token reservation or saved credential."""
    def __init__(self, settings, *, transport=None, secrets=None):
        for name in ("httpx", "httpcore"):
            logging.getLogger(name).setLevel(logging.WARNING)
        self.settings = settings
        self.transport = transport
        self.secrets = secrets or EnvironmentSecretResolver()

    async def test(self, provider, model=None):
        result = dict(success=False, code="AI_CONNECTION_FAILED", provider_code=provider["code"],
                      model_code=model["code"] if model else None, model_available=None, checked_at=utc_now())
        try:
            base = validate_base_url(provider["base_url"], provider["provider_kind"], self.settings.environment)
            secret = self.secrets.resolve(provider["secret_reference"])
            headers = {"Authorization": "Bearer " + secret.get_secret_value()} if secret else {}
            timeout = min(10, self.settings.provider_timeout_seconds)
            async with asyncio.timeout(timeout), httpx.AsyncClient(timeout=timeout, verify=True,
                    follow_redirects=False, trust_env=False, transport=self.transport) as client:
                async with client.stream("GET", openai_endpoint(base, "models"), headers=headers) as response:
                    if response.status_code in {401, 403}:
                        return {**result, "code": "AI_CONNECTION_AUTH_REJECTED"}
                    if response.status_code in {404, 405, 501}:
                        return {**result, "code": "AI_CONNECTION_MODELS_UNSUPPORTED"}
                    if response.status_code == 429:
                        return {**result, "code": "AI_CONNECTION_RATE_LIMITED"}
                    if not 200 <= response.status_code < 300:
                        return result
                    if response.headers.get("content-type", "").split(";", 1)[0].lower() != "application/json":
                        return {**result, "code": "AI_CONNECTION_INVALID_RESPONSE"}
                    body = bytearray()
                    async for chunk in response.aiter_bytes():
                        if len(body) + len(chunk) > 1048576:
                            return {**result, "code": "AI_CONNECTION_INVALID_RESPONSE"}
                        body.extend(chunk)
            document = json.loads(body)
            rows = document.get("data") if isinstance(document, dict) else None
            if not isinstance(rows, list) or any(not isinstance(row, dict) or not isinstance(row.get("id"), str) for row in rows):
                return {**result, "code": "AI_CONNECTION_INVALID_RESPONSE"}
            if model is not None:
                available = any(row["id"] == model["provider_model_name"] for row in rows)
                return {**result, "success": available, "model_available": available,
                        "code": "AI_CONNECTION_OK" if available else "AI_CONNECTION_MODEL_NOT_FOUND"}
            return {**result, "success": True, "code": "AI_CONNECTION_OK"}
        except (httpx.TimeoutException, TimeoutError):
            return {**result, "code": "AI_CONNECTION_TIMEOUT"}
        except ExecutionError:
            return {**result, "code": "AI_CONNECTION_CONFIGURATION_INVALID"}
        except httpx.RequestError:
            return result
        except (ValueError, TypeError, UnicodeError):
            return {**result, "code": "AI_CONNECTION_INVALID_RESPONSE"}
