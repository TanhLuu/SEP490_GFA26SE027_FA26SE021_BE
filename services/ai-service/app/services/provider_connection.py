import asyncio
import json
import logging
from urllib.parse import urlsplit, urlunsplit

import httpx

from app.db.base import utc_now
from app.services.errors import ExecutionError
from app.providers.openai_compatible import OpenAiCompatibleTransport
from app.services.model_selector import validate_base_url


class ProviderConnectionTester:
    """Read-only protocol probe: no model generation."""
    def __init__(self, settings, *, transport=None):
        self.settings = settings
        # Optional HTTP transport (tests use a mock).
        self.transport = transport
        for name in ("httpx", "httpcore"):
            logging.getLogger(name).setLevel(logging.WARNING)

    async def model_kinds(self, provider, model_name):
        """Read Ollama's declared capabilities, never infer them from /models.

        Other OpenAI-compatible servers may not expose this metadata. None means
        unknown, including unavailable servers; it must not be reported as proof
        that a model supports either operation. No inference request is sent.
        """
        try:
            base = validate_base_url(provider["base_url"])
            parts = urlsplit(base)
            if parts.path not in {"", "/v1"}:
                return None
            timeout = min(3, self.settings.provider_timeout_seconds)
            async with asyncio.timeout(timeout), httpx.AsyncClient(timeout=timeout, verify=True,
                    follow_redirects=False, trust_env=False, transport=self.transport) as client:
                async with client.stream("POST", urlunsplit(parts._replace(path="/api/show")),
                                         json={"model": model_name}) as response:
                    if response.status_code != 200 or response.headers.get("content-type", "").split(";", 1)[0].lower() != "application/json":
                        return None
                    body = bytearray()
                    async for chunk in response.aiter_bytes():
                        if len(body) + len(chunk) > 1048576:
                            return None
                        body.extend(chunk)
            document = json.loads(body)
            capabilities = document.get("capabilities") if isinstance(document, dict) else None
            if not isinstance(capabilities, list) or any(not isinstance(c, str) for c in capabilities):
                return None
            return tuple(kind for capability, kind in (("completion", "CHAT"), ("embedding", "EMBEDDING"))
                         if capability in capabilities)
        except (ExecutionError, httpx.RequestError, TimeoutError, ValueError, TypeError, UnicodeError):
            return None

    async def test(self, provider, model=None, *, discovery=False):
        result = dict(success=False, code="AI_CONNECTION_FAILED", provider_code=provider["code"],
                      model_code=model["code"] if model else None, model_available=None,
                      model_kind_supported=None, checked_at=utc_now())
        adapter = OpenAiCompatibleTransport(self.settings, http_transport=self.transport)
        try:
            base = validate_base_url(provider["base_url"])
        except ExecutionError:
            return {**result, "code": "AI_CONNECTION_CONFIGURATION_INVALID"}
        probe = await adapter.probe(base, model["provider_model_name"] if model else None)
        result = {**result, "success": probe.success, "code": probe.code, "model_available": probe.model_available}
        if model and model.get("model_kind") and (probe.success or probe.code == "AI_CONNECTION_MODEL_NOT_FOUND"):
            kinds = await self.model_kinds(provider, model["provider_model_name"])
            if kinds is not None:
                supported = model["model_kind"] in kinds
                # /api/show also resolves Ollama aliases such as name:latest.
                result = {**result, "success": supported, "model_available": True, "model_kind_supported": supported,
                          "code": "AI_CONNECTION_OK" if supported else "AI_CONNECTION_MODEL_KIND_UNSUPPORTED"}
        if discovery:
            result["models"] = list(probe.models)
        return result
