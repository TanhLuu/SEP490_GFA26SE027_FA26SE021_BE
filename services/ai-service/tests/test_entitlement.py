from datetime import timedelta
from uuid import uuid4
import asyncio
import json

import httpx
import pytest
from sqlalchemy import delete, func, select

from app.db.base import utc_now
from app.main import create_app
from app.models.entitlement import AiEntitlementProjection
from app.models import AiExecution, AiTenantConfiguration, AiTokenBudgetReservation
from app.models.entitlement import AiEntitlementProjection
from app.schemas.entitlement import EntitlementSnapshot
from app.services.entitlement import EntitlementProjection
from app.services.token_budget import TokenBudget
from advisory_helpers import configure_provider
from conftest import migrate, test_database_url as database_url
from controlled_provider import controlled_provider
from service_tokens import ServiceTokens
from test_event_planning import PROPOSAL
from test_company_membership import snapshot as company_snapshot
from app.schemas.company_membership import CompanyMembershipSnapshot
from app.services.company_membership import CompanyMembershipProjection

PATH = "/internal/ai/entitlements"
PLAN = "/internal/ai/events/plan"


def snapshot(tenant, revision=1, entitled=True, **changes):
    at = utc_now()
    return EntitlementSnapshot(tenant_id=tenant, capability_code="AI_ACCESS", is_entitled=entitled,
        source_revision=revision, effective_from=at, effective_until=at+timedelta(minutes=2),
        source_subscription_id=uuid4(), source_plan_version_id=uuid4(), source_evaluated_at=at, **{
            "ai_models": [dict(provider_code="local", model_code="controlled")], "ai_token_policy": {}, **changes})


def setup(tmp_path, workflow):
    url = database_url(workflow); migrate(url, "downgrade", "base"); migrate(url)
    keys = ServiceTokens(tmp_path / "public.pem", subject="platform-tenant-service")
    settings = keys.settings(connection=url, AI_PLATFORM_ENTITLEMENT_KEY_ID=keys.kid)
    return keys, create_app(settings)


def headers(keys):
    return {"Authorization": "Bearer "+keys.token(), "X-Correlation-Id": "entitlement-test"}


async def test_projection_authenticated_insert_replay_and_tenant_isolation(tmp_path):
    keys, app = setup(tmp_path, "entitlement_projection")
    tenant, other = uuid4(), uuid4()
    value = snapshot(tenant)
    async with app.router.lifespan_context(app):
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
            body = value.model_dump(mode="json")
            assert (await client.put(PATH, json=body)).status_code == 401
            assert (await client.put(PATH, json=body, headers={"Authorization":"Bearer invalid", "X-Correlation-Id":"a"})).status_code == 401
            assert (await client.put(PATH, json=body, headers={"Authorization":"Bearer "+keys.token()})).status_code == 400
            unauthorized = keys.token(changes={"sub":"company-membership-service", "service":"company-membership-service"})
            assert (await client.put(PATH, content="{", headers={**headers(keys), "Authorization":"Bearer "+unauthorized,
                "Content-Type":"application/json", "X-Role":"SUPER_ADMIN", "X-Tenant":str(tenant)})).status_code == 403
            response = await client.put(PATH, json=body, headers=headers(keys))
            assert response.status_code == 200 and response.json()["status"] == "APPLIED"
            assert response.headers["X-Correlation-Id"] == "entitlement-test"
            async with app.state.database.sessions() as session:
                before = await session.get(AiEntitlementProjection, (tenant, "AI_ACCESS")); synced = before.synced_at
            assert (await client.put(PATH, json=body, headers=headers(keys))).json()["status"] == "REPLAY"
            assert (await client.put(PATH, json=snapshot(other, entitled=False).model_dump(mode="json"), headers=headers(keys))).status_code == 200
            for invalid in ({"source_revision":True}, {"source_revision":0}, {"capability_code":"PREMIUM"},
                            {"price":99}, {"effective_until":None}, {"is_entitled":"true"}):
                assert (await client.put(PATH, json={**body, **invalid}, headers=headers(keys))).status_code == 422
            # Another trusted key cannot impersonate this dedicated Platform writer.
            from types import MappingProxyType
            verifier = app.state.service_verifier
            app.state.service_verifier = type(verifier)(verifier.issuer, verifier.audience, verifier.subjects,
                MappingProxyType({**verifier.keys, "other-service-key":keys.key.public_key()}))
            wrong_key = keys.token(headers={"kid":"other-service-key"})
            assert (await client.put(PATH, json=body, headers={**headers(keys),"Authorization":"Bearer "+wrong_key})).status_code == 403
            async with app.state.database.sessions() as session:
                assert (await session.get(AiEntitlementProjection, (tenant,"AI_ACCESS"))).synced_at == synced
                assert not (await session.get(AiEntitlementProjection, (other,"AI_ACCESS"))).is_entitled
                assert await session.scalar(select(func.count()).select_from(AiExecution)) == 0
                assert await session.scalar(select(func.count()).select_from(AiTokenBudgetReservation)) == 0


async def test_projection_stale_disable_conflict_and_concurrent_ordering(tmp_path):
    keys, app = setup(tmp_path, "entitlement_ordering")
    tenant = uuid4(); first = snapshot(tenant, 10)
    newer = first.model_copy(update={"source_revision":11, "is_entitled":False})
    async with app.router.lifespan_context(app):
        project = EntitlementProjection(app.state.database)
        assert (await project.ingest(first))["status"] == "APPLIED"
        await project.ingest(newer)
        assert (await project.ingest(first))["status"] == "STALE"
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
            conflict = newer.model_copy(update={"is_entitled":True})
            response = await client.put(PATH, json=conflict.model_dump(mode="json"), headers=headers(keys))
            assert response.status_code == 409 and response.json()["code"] == "AI_ENTITLEMENT_SOURCE_CONFLICT"
        await asyncio.gather(*(project.ingest(newer.model_copy(update={"source_revision":revision,
            "is_entitled":revision < 20})) for revision in (15, 20, 12, 19, 18)))
        async with app.state.database.sessions() as session:
            row = await session.get(AiEntitlementProjection, (tenant,"AI_ACCESS"))
            assert row.source_revision == 20 and not row.is_entitled


async def test_missing_false_expired_and_future_denied_before_reservation_provider(tmp_path, monkeypatch):
    keys, app = setup(tmp_path, "entitlement_gate")
    tenant = uuid4()
    with controlled_provider(json.dumps(PROPOSAL), "must-not-call") as server:
        async with app.router.lifespan_context(app):
            db = app.state.database
            await configure_provider(db, server, tenant)
            async with db.sessions.begin() as session:
                await session.execute(delete(AiEntitlementProjection))
            budget = TokenBudget(db, app.state.settings)
            # Token counters only: ingesting a package policy legitimately flips policy_configured.
            async def counters():
                return {k: v for k, v in (await budget.usage(tenant)).items() if k != "policy_configured"}
            before = await counters()
            async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
                async def denied():
                    response = await client.post(PLAN, json={"tenant_id":str(tenant), "objective":"ERP workshop"}, headers=headers(keys))
                    assert response.status_code == 403 and response.json()["code"] == "AI_ENTITLEMENT_DENIED"
                    assert not server.calls and await counters() == before
                    async with db.sessions() as session:
                        assert await session.scalar(select(func.count()).select_from(AiExecution)) == 0
                        assert await session.scalar(select(func.count()).select_from(AiTokenBudgetReservation)) == 0
                await denied()
                value = snapshot(tenant, entitled=False)
                project = EntitlementProjection(db); await project.ingest(value); await denied()
                value = value.model_copy(update={"source_revision":2,"is_entitled":True})
                await project.ingest(value)
                monkeypatch.setattr("app.services.entitlement.utc_now", lambda: value.effective_until)
                await denied()  # Exact half-open end, no new snapshot/domain version needed.
                monkeypatch.setattr("app.services.entitlement.utc_now", lambda: value.effective_from-timedelta(seconds=1))
                await denied()


async def test_entitled_event_plan_keeps_smart_context_and_usage_across_updates(tmp_path):
    keys, app = setup(tmp_path, "entitlement_event")
    tenant, other = uuid4(), uuid4()
    with controlled_provider(json.dumps(PROPOSAL), "synthetic") as server:
        async with app.router.lifespan_context(app):
            db = app.state.database; await configure_provider(db, server, tenant)
            await CompanyMembershipProjection(db, app.state.settings).ingest(CompanyMembershipSnapshot(**company_snapshot(tenant)))
            project = EntitlementProjection(db); budget = TokenBudget(db, app.state.settings)
            async with db.sessions() as session:
                row = await session.get(AiEntitlementProjection, (tenant,"AI_ACCESS"))
                value = EntitlementSnapshot(**{key: getattr(row,key) for key in EntitlementSnapshot.model_fields})
            async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
                body = {"tenant_id":str(tenant),"objective":"ERP workshop for association members"}
                result = await client.post(PLAN, json=body, headers=headers(keys))
                assert result.status_code == 200 and result.json()["proposal"] == PROPOSAL
                assert len(server.calls) == 1
                assert "ERP" in server.calls[0]["payload"]["messages"][1]["content"]
                assert server.calls[0]["payload"]["response_format"]["json_schema"]["strict"] is True
                before = await budget.usage(tenant)
                assert before["daily"]["used_tokens"] == 12 and before["daily"]["reserved_tokens"] == 0
                await project.ingest(value.model_copy(update={"source_revision":2, "is_entitled":False}))
                assert (await client.post(PLAN,json=body,headers=headers(keys))).status_code == 403
                assert await budget.usage(tenant) == before
                await project.ingest(value.model_copy(update={"source_revision":3, "source_subscription_id":uuid4(), "source_plan_version_id":uuid4()}))
                assert await budget.usage(tenant) == before
                async with db.sessions.begin() as session:
                    config = await session.get(AiEntitlementProjection, (tenant, "AI_ACCESS"))
                    config.is_entitled = False
                assert (await client.post(PLAN,json=body,headers=headers(keys))).json()["code"] == "AI_ENTITLEMENT_DENIED"
                async with db.sessions.begin() as session:
                    config = await session.get(AiEntitlementProjection, (tenant, "AI_ACCESS"))
                    config.is_entitled = True; config.ai_token_policy = dict(daily_total_token_budget=1)
                assert (await client.post(PLAN,json=body,headers=headers(keys))).status_code == 429
                assert (await client.post(PLAN,json={**body,"tenant_id":str(other)},headers=headers(keys))).status_code == 403
                final = await budget.usage(tenant)
                assert len(server.calls) == 1
                for period in ("daily", "monthly"):
                    assert final[period]["used_tokens"] == before[period]["used_tokens"]
                    assert final[period]["reserved_tokens"] == before[period]["reserved_tokens"] == 0
