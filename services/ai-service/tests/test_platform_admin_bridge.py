import json

import httpx

from app.db.session import Database
from app.main import create_app
from app.auth.service_jwt import ServiceJwtVerifier
from app.grpc_server import AiInternalServicer
from app.grpc_gen.ai_service_pb2 import SyncEntitlementsRequest
from app.db.base import utc_now
from datetime import timedelta
from uuid import uuid4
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
    async def check(self, command):
        return {"success": True, "code": "AI_CONNECTION_OK"}
    monkeypatch.setattr("app.api.routes.admin.TestConnectionCommandHandler.handle", check)
    async def delete(self, command):
        assert command.code == "local" or (command.code == "chat" and command.provider_code == "local")
        return {"deleted": True}
    monkeypatch.setattr("app.api.routes.admin.DeleteProviderCommandHandler.handle", delete)
    monkeypatch.setattr("app.api.routes.admin.DeleteModelCommandHandler.handle", delete)
    async def policy(self, query):
        return {"tenant_id": str(query.tenant_id), "ai_models": [{"provider_code": "local", "model_code": "chat"}]}
    monkeypatch.setattr("app.api.routes.admin.GetTenantModelPolicyQueryHandler.handle", policy)
    async def statistics(self, query):
        return {"models": [], "accounted_tokens_all_time": 0}
    monkeypatch.setattr("app.api.routes.admin.GetStatisticsQueryHandler.handle", statistics)
    headers = {"Authorization": "Bearer " + platform.token(), "X-Correlation-Id": "admin-boundary"}
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
        assert (await client.get("/internal/ai/admin/providers", headers=headers)).status_code == 200
        assert (await client.get("/internal/ai/admin/statistics", headers=headers)).status_code == 200
        assert (await client.request("DELETE", "/internal/ai/admin/providers/local", headers=headers, json={})).status_code == 200
        assert (await client.request("DELETE", "/internal/ai/admin/models/chat?provider_code=local", headers=headers, json={})).status_code == 200
        assert (await client.request("DELETE", "/internal/ai/admin/models/chat", headers=headers, json={})).status_code == 422
        assert (await client.put("/internal/ai/admin/tenants/00000000-0000-4000-8000-000000000001/configuration", headers=headers, json={})).status_code == 404
        assert (await client.post("/internal/ai/admin/providers/local/test", headers=headers, json={})).status_code == 200
        assert (await client.post("/internal/ai/admin/models/chat/test", headers=headers, json={"provider_code": "local"})).status_code == 200
        assert (await client.get("/internal/ai/admin/tenants/00000000-0000-4000-8000-000000000001/model-policy", headers=headers)).status_code == 200
        forged = other.token(changes={"sub": platform.subject, "service": platform.subject})
        assert (await client.get("/internal/ai/admin/providers", headers={**headers, "Authorization": "Bearer " + forged})).status_code == 403
        assert (await client.post("/internal/ai/admin/providers/local/test", headers={**headers, "Authorization": "Bearer " + forged}, json={})).status_code == 403
        assert (await client.request("DELETE", "/internal/ai/admin/providers/local", headers={**headers, "Authorization": "Bearer " + forged}, json={})).status_code == 403
        assert (await client.request("DELETE", "/internal/ai/admin/models/chat?provider_code=local", headers={**headers, "Authorization": "Bearer " + forged}, json={})).status_code == 403
        assert (await client.get("/internal/ai/admin/providers", headers={**headers, "Authorization": "Bearer bad"})).status_code == 401
    denied = create_app(settings.model_copy(update={"admin_service_subjects": ""}))
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=denied), base_url="http://test") as client:
        assert (await client.get("/internal/ai/admin/providers", headers=headers)).status_code == 403


async def test_grpc_sync_preserves_order_and_acknowledges_policy_under_the_platform_key(tmp_path, monkeypatch):
    token = ServiceTokens(tmp_path / "platform.pem", subject="platform-tenant-service", kid="platform-sync")
    settings = token.settings(AI_PLATFORM_ENTITLEMENT_KEY_ID=token.kid)
    seen = []
    async def ingest(self, command):
        seen.append(command.body.model_dump()["ai_models"])
        assert command.body.ai_token_policy.daily_total_token_budget == 1000
    monkeypatch.setattr("app.grpc_server.SyncEntitlementCommandHandler.handle", ingest)
    # Command handler constructs no projection transaction until handle is invoked.
    database = Database(None)
    class Context:
        def invocation_metadata(self):
            return [("authorization", "Bearer " + token.token()), ("x-correlation-id", "policy-sync")]
        async def abort(self, status, detail):
            raise AssertionError(detail)
    now = utc_now()
    policy = [{"provider_code": "local", "model_code": "second"}, {"provider_code": "local", "model_code": "first"}]
    request = SyncEntitlementsRequest(tenant_id=str(uuid4()), capability_code="AI_ACCESS", is_entitled=True,
        effective_from=now.isoformat(), effective_until=(now + timedelta(seconds=120)).isoformat(),
        source_subscription_id=str(uuid4()), source_plan_version_id=str(uuid4()), source_revision=1,
        source_evaluated_at=now.isoformat(), ai_models_json=json.dumps(policy),
        ai_token_policy_json=json.dumps({"daily_total_token_budget":1000}))
    result = await AiInternalServicer(database, settings, ServiceJwtVerifier.from_settings(settings)).SyncEntitlements(request, Context())
    assert result.success and result.model_policy_applied and result.token_policy_applied and seen == [policy]
