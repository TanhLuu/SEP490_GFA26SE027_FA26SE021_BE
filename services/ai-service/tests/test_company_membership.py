import asyncio
import json
from datetime import timedelta
from uuid import uuid4

import httpx
from sqlalchemy import func, select, update

from app.main import create_app
from app.models import AiExecution, AiMatchCandidate
from app.services.company_membership import CompanyMembershipProjection
from app.services.maintenance import ProjectionMaintenance
from app.db.base import utc_now
from conftest import migrate, test_database_url as database_url
from service_tokens import ServiceTokens

PATH = "/internal/ai/company-memberships"


def snapshot(tenant, **changes):
    return dict(tenant_id=str(tenant), company_id=str(uuid4()), membership_id=str(uuid4()), company_version=0,
        membership_version=0, eligible=True, display_name="Public member", description="Public ERP profile",
        industries=["MANUFACTURING"], **changes)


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
            newer = {**body,"company_version":2,"membership_version":1,"industries":["Cloud"]}
            assert (await client.put(PATH,json=newer,headers=headers)).json()["status"] == "APPLIED"
            for old in (body, {**body,"company_version":3,"membership_version":0}):
                assert (await client.put(PATH,json=old,headers=headers)).json()["status"] == "STALE_IGNORED"
            assert (await client.put(PATH,json={**newer,"description":"conflict"},headers=headers)).status_code == 409
            foreign = {**body,"tenant_id":str(other)}
            assert (await client.put(PATH,json=foreign,headers=headers)).json()["status"] == "APPLIED"
            async with database.sessions() as session:
                own = await session.scalar(select(AiMatchCandidate).where(AiMatchCandidate.tenant_id == tenant, AiMatchCandidate.is_active))
                foreign_row = await session.scalar(select(AiMatchCandidate).where(AiMatchCandidate.tenant_id == other, AiMatchCandidate.is_active))
                assert json.loads(own.profile_text)["industries"] == ["Cloud"]
                assert json.loads(foreign_row.profile_text)["industries"] == ["MANUFACTURING"]
            tombstone = {**newer,"membership_version":2,"eligible":False,"display_name":None,"description":None,
                "industries":[]}
            assert not (await client.put(PATH,json=tombstone,headers=headers)).json()["is_active"]
            assert (await client.put(PATH,json=newer,headers=headers)).json()["status"] == "STALE_IGNORED"
            async with database.sessions() as session:
                assert await session.scalar(select(func.count()).select_from(AiMatchCandidate).where(AiMatchCandidate.tenant_id == tenant, AiMatchCandidate.is_active)) == 0
                assert await session.scalar(select(func.count()).select_from(AiMatchCandidate).where(AiMatchCandidate.tenant_id == other, AiMatchCandidate.is_active)) == 1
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
