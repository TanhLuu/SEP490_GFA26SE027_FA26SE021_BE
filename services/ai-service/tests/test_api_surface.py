import json
import logging

import httpx
import pytest
from pydantic import ValidationError

from usage_policy_helpers import PolicySettings as Settings
from app.core.logging import SafeFormatter
from app.main import create_app
from service_tokens import ADMIN_PATHS, INTERNAL_PATHS, ServiceTokens


async def test_service_safety_workflow(tmp_path):
    settings = Settings(AI_ENVIRONMENT="Development", ConnectionStrings__DefaultConnection=None)
    application = create_app(settings)
    async with application.router.lifespan_context(application):
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=application), base_url="http://test") as client:
            assert (await client.get("/health")).json() == {"status": "healthy", "service": "ai-service"}
            response = await client.get("/api/system/info")
            assert response.status_code == 200
            assert response.json() == {"service": "ai-service", "version": "0.1.0", "environment": "Development"}
            assert (await client.get("/swagger")).status_code == 200
            document = (await client.get("/swagger/v1/swagger.json")).json()
            assert set(document["paths"]) == {"/health", "/health/ready", "/api/system/info"} | set(INTERNAL_PATHS) | set(ADMIN_PATHS)
            assert sum(len(operations) for operations in document["paths"].values()) == 3 + len(INTERNAL_PATHS) + sum(map(len, ADMIN_PATHS.values()))
            assert not {"password", "connection_string", "secret_reference", "token"} & set(response.json())

    keys = ServiceTokens(tmp_path / "public.pem")
    production = create_app(keys.settings("Production"))
    async with production.router.lifespan_context(production):
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=production), base_url="http://test") as client:
            for route in ("/swagger", "/swagger/v1/swagger.json", "/redoc", "/docs", "/openapi.json"):
                assert (await client.get(route)).status_code == 404
            assert (await client.get("/health")).status_code == 200
            assert (await client.get("/health/ready")).status_code == 503

    for invalid in ("mysql://unsafe-secret@host/database", "not-a-url-unsafe-secret"):
        with pytest.raises(ValidationError) as rejected:
            Settings(ConnectionStrings__DefaultConnection=invalid)
        assert "unsafe-secret" not in str(rejected.value)
    record = logging.LogRecord("bizconnect.ai", logging.ERROR, "", 0, "controlled_error", (), None)
    assert json.loads(SafeFormatter("Production").format(record)) == {
        "service": "ai-service", "environment": "Production", "level": "ERROR", "event": "controlled_error",
    }
