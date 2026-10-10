import json

import httpx

from app.db.session import Database
from app.main import create_app
from service_tokens import ServiceTokens


async def test_platform_admin_requires_dedicated_key_and_explicit_admin_allowlist(tmp_path, monkeypatch):
    platform = ServiceTokens(tmp_path / "platform.pem", subject="platform-tenant-service", kid="platform-admin")
    other = ServiceTokens(tmp_path / "other.pem", subject="company-membership-service", kid="company")
    trusted = json.dumps([
        {"kid": platform.kid, "public_key_path": str(platform.public_path)},
        {"kid": other.kid, "public_key_path": str(other.public_path)},
    ])
    settings = platform.settings(AI_ADMIN_SERVICE_SUBJECTS=platform.subject,
        AI_PLATFORM_ENTITLEMENT_KEY_ID=platform.kid, AI_IAM_TRUSTED_KEYS_JSON=trusted)
    app = create_app(settings)
    app.state.database = Database(None)

    async def providers(self, query):
        return []
    monkeypatch.setattr("app.api.routes.admin.ListProvidersQueryHandler.handle", providers)
    monkeypatch.setattr("app.application.features.admin.handlers.configuration_service", lambda database, settings: object())
    headers = {"Authorization": "Bearer " + platform.token(), "X-Correlation-Id": "admin-boundary"}
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
        assert (await client.get("/internal/ai/admin/providers", headers=headers)).status_code == 200
        forged = other.token(changes={"sub": platform.subject, "service": platform.subject})
        assert (await client.get("/internal/ai/admin/providers", headers={**headers, "Authorization": "Bearer " + forged})).status_code == 403
        assert (await client.get("/internal/ai/admin/providers", headers={**headers, "Authorization": "Bearer bad"})).status_code == 401
    denied = create_app(settings.model_copy(update={"admin_service_subjects": ""}))
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=denied), base_url="http://test") as client:
        assert (await client.get("/internal/ai/admin/providers", headers=headers)).status_code == 403
