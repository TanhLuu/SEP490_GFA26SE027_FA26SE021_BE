import asyncio
import json
from datetime import timedelta
from uuid import uuid4

import httpx
import pytest
from sqlalchemy import func, select, update

from app.main import create_app
from app.models import AiExecution, AiMatchCandidate
from app.schemas.company_membership import CompanyMembershipSnapshot
from app.services.company_membership import CompanyMembershipProjection, compose_planning_context
from app.services.errors import ExecutionError
from app.services.token_budget import TokenBudget
from app.services.maintenance import ProjectionMaintenance
from app.db.base import utc_now
from advisory_helpers import configure_provider
from conftest import migrate, test_database_url as database_url
from controlled_provider import controlled_provider
from service_tokens import ServiceTokens
from test_event_planning import PROPOSAL

PATH = "/internal/ai/company-memberships"


def snapshot(tenant, **changes):
    return dict(tenant_id=str(tenant), company_id=str(uuid4()), membership_id=str(uuid4()), company_version=0,
        membership_version=0, eligible=True, display_name="Public member", description="Public ERP profile",
        industries=["MANUFACTURING"], capabilities=["ERP"], products=["Automation"], **changes)


async def test_company_projection_authenticated_replay_versions_deactivation_and_tenants(tmp_path):
    url = database_url("cm_projection"); migrate(url, "downgrade", "base"); migrate(url)
    keys = ServiceTokens(tmp_path / "public.pem", subject="company-membership-service")
    app = create_app(keys.settings(connection=url)); tenant, other = uuid4(), uuid4()
    headers = {"Authorization":"Bearer "+keys.token(), "X-Correlation-Id":"company-sync"}
    body = snapshot(tenant)
    async with app.router.lifespan_context(app):
        database = app.state.database
        service = CompanyMembershipProjection(database, app.state.settings)
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
            assert (await client.put(PATH, json=body)).status_code == 401
            # An allowlisted non-owner still cannot publish authoritative Company snapshots.
            app.state.service_verifier = type(app.state.service_verifier)(app.state.service_verifier.issuer,
                app.state.service_verifier.audience, frozenset({"company-membership-service","other-service"}), app.state.service_verifier.keys)
            denied = {**headers,"Authorization":"Bearer "+keys.token(changes={"sub":"other-service","service":"other-service"}),"X-Role":"SUPER_ADMIN"}
            assert (await client.put(PATH, json=body, headers=denied)).status_code == 403
            for changes in ({"bank_account":"private"}, {"company_version":-1}, {"eligible":"true"},
                            {"industries":["x"]*21}, {"tenant_id":str(uuid4())[:-1]}):
                assert (await client.put(PATH, json={**body,**changes}, headers=headers)).status_code == 422
            first = (await client.put(PATH, json=body, headers=headers)).json()
            replay = await asyncio.gather(*(client.put(PATH, json=body, headers=headers) for _ in range(3)))
            assert all(r.json()["status"] == "DUPLICATE" and r.json()["candidate_id"] == first["candidate_id"] for r in replay)
            newer = {**body,"company_version":2,"membership_version":1,"capabilities":["Cloud"]}
            assert (await client.put(PATH,json=newer,headers=headers)).json()["status"] == "APPLIED"
            for old in (body, {**body,"company_version":3,"membership_version":0}):
                assert (await client.put(PATH,json=old,headers=headers)).json()["status"] == "STALE_IGNORED"
            assert (await client.put(PATH,json={**newer,"description":"conflict"},headers=headers)).status_code == 409
            foreign = {**body,"tenant_id":str(other)}
            assert (await client.put(PATH,json=foreign,headers=headers)).json()["status"] == "APPLIED"
            assert (await service.aggregate(tenant))["capabilities"] == [{"label":"Cloud","count":1}]
            assert (await service.aggregate(other))["capabilities"] == [{"label":"ERP","count":1}]
            tombstone = {**newer,"membership_version":2,"eligible":False,"display_name":None,"description":None,
                "industries":[],"capabilities":[],"products":[]}
            assert not (await client.put(PATH,json=tombstone,headers=headers)).json()["is_active"]
            assert (await client.put(PATH,json=newer,headers=headers)).json()["status"] == "STALE_IGNORED"
            assert await service.aggregate(tenant) is None and (await service.aggregate(other))["active_member_count"] == 1
            async with database.sessions.begin() as session:
                await session.execute(update(AiMatchCandidate).where(AiMatchCandidate.tenant_id == tenant).values(updated_at=utc_now()-timedelta(days=100)))
            await ProjectionMaintenance(database,app.state.settings.model_copy(update={"maintenance_enabled":True,"projection_purge_after_days":30})).purge_obsolete()
            assert (await client.put(PATH,json=body,headers=headers)).json()["status"] == "STALE_IGNORED"
            assert (await client.put("/internal/ai/match-candidates",json=dict(tenant_id=str(tenant),
                external_candidate_id="cm:"+body["company_id"],source_version="spoof",profile_text="override"),headers=headers)).status_code == 400
            assert (await client.post("/internal/ai/match-candidates/deactivate",json=dict(tenant_id=str(other),
                external_candidate_id="cm:"+body["company_id"]),headers=headers)).status_code == 400
        async with database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiExecution)) == 0
            assert await session.scalar(select(func.count()).select_from(AiMatchCandidate)) == 2


async def test_company_aggregate_bounded_deterministic_and_zero_provider_calls(tmp_path):
    url = database_url("cm_aggregate"); migrate(url,"downgrade","base"); migrate(url)
    keys = ServiceTokens(tmp_path / "public.pem")
    app = create_app(keys.settings(connection=url)); tenant, other = uuid4(), uuid4()
    async with app.router.lifespan_context(app):
        service = CompanyMembershipProjection(app.state.database, app.state.settings)
        for i in range(30):
            body = snapshot(tenant)
            body.update(industries=[f"Industry-{i:02d}"],capabilities=[f"Capability-{i:02d}-"+"é"*120],products=[f"Product-{i:02d}"])
            await service.ingest(CompanyMembershipSnapshot(**body))
        aggregate = await service.aggregate(tenant)
        assert aggregate == await service.aggregate(tenant)
        assert aggregate["active_member_count"] == 30 and len(aggregate["industries"]) <= 20
        assert len(json.dumps(aggregate,ensure_ascii=False).encode()) <= 6000
        assert "Public member" not in json.dumps(aggregate)
        assert await service.aggregate(other) is None
        assert compose_planning_context({"objective":"old"},None) == {"objective":"old"}
        with pytest.raises(ExecutionError): compose_planning_context({"objective":"x"*24000},aggregate)
        async with app.state.database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiExecution)) == 0


async def test_event_planning_composes_local_membership_preserves_caller_and_budget(tmp_path):
    url = database_url("cm_planning"); migrate(url,"downgrade","base"); migrate(url)
    keys = ServiceTokens(tmp_path / "public.pem")
    settings = keys.settings(connection=url); app = create_app(settings); tenant, other = uuid4(), uuid4()
    with controlled_provider(json.dumps(PROPOSAL), "safe-controlled-error") as server:
        async with app.router.lifespan_context(app):
            database = app.state.database
            await configure_provider(database,server,tenant,other)
            service = CompanyMembershipProjection(database,settings)
            await service.ingest(CompanyMembershipSnapshot(**snapshot(tenant)))
            await service.ingest(CompanyMembershipSnapshot(**{**snapshot(other),"industries":["TENANT-B-ONLY"]}))
            before = await TokenBudget(database,settings).usage(tenant)
            assert before["daily"]["used_tokens"] == 0
            headers = {"Authorization":"Bearer "+keys.token(),"X-Correlation-Id":"cm-plan","Idempotency-Key":"composition"}
            body = {"tenant_id":str(tenant),"objective":"Plan an ERP workshop", "context":{"member_segments":[{"label":"Caller segment","count":90}]}}
            async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app),base_url="http://test") as client:
                first = await client.post("/internal/ai/events/plan",json=body,headers=headers)
                assert first.status_code == 200 and first.json()["proposal"] == PROPOSAL and len(server.calls) == 1
                prompt = server.calls[0]["payload"]["messages"][1]["content"]
                assert "local_company_membership" in prompt and "MANUFACTURING" in prompt and "Caller segment" in prompt
                assert "TENANT-B-ONLY" not in prompt and "Public member" not in prompt
                assert server.calls[0]["payload"]["response_format"]["json_schema"]["strict"] is True
                assert (await client.post("/internal/ai/events/plan",json=body,headers=headers)).json()["duplicate"]
                assert len(server.calls) == 1
                after = await TokenBudget(database,settings).usage(tenant)
                assert after["daily"]["used_tokens"] == 12 and after["daily"]["reserved_tokens"] == 0
                # No local projection stays backward compatible; existing 25 tests also prove the no-projection path.
                large = {**body,"objective":"x"*4000,"constraints":["é"*900]*10,"audience_hints":["é"*100]*10}
                assert (await client.post("/internal/ai/events/plan",json=large,headers={**headers,"Idempotency-Key":"bounds"})).status_code in {400,422}
                assert len(server.calls) == 1
