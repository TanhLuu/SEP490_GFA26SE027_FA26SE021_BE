from datetime import datetime, timedelta, timezone
from decimal import Decimal
from uuid import UUID, uuid4
import asyncio
import httpx
import pytest
from pydantic import ValidationError
from sqlalchemy import select, func
from app.main import create_app
from app.models import AiEngagementAnalysis, AiExecution
from app.schemas.engagement_risk import EngagementRiskBody
from app.services.engagement_risk import calculate
from conftest import migrate, test_database_url as database_url
from service_tokens import ServiceTokens


def context():
    end = datetime.now(timezone.utc) - timedelta(seconds=1)
    return dict(tenant_id=str(uuid4()), company_id=str(uuid4()), membership_id=str(uuid4()), membership_active=True,
        attended_events=0, responded_surveys=0, window_start=(end-timedelta(days=30)).isoformat(),
        window_end=end.isoformat(), membership_captured_at=end.isoformat(), activity_captured_at=end.isoformat())


def test_engagement_risk_explicit_formula_boundaries_and_metadata_allowlist():
    base = context()
    for active, events, surveys, score, risk in [(False,0,0,0,"HIGH"),(True,0,0,20,"HIGH"),
        (True,0,2,40,"MEDIUM"),(True,2,2,70,"LOW"),(True,4,2,100,"LOW"),(True,100,100,100,"LOW")]:
        result = calculate(EngagementRiskBody(**{**base,"membership_active":active,"attended_events":events,"responded_surveys":surveys}))
        assert result[:2] == (Decimal(score),risk)
    for invalid in ({"private_chat":"not accepted"},{"attended_events":-1},{"responded_surveys":"2"},
                    {"tenant_id":str(uuid4()).replace("a","z")+"invalid"},{"membership_active":1}):
        with pytest.raises(ValidationError):
            EngagementRiskBody(**{**base,**invalid})


async def test_engagement_risk_signed_scope_atomic_replay_stale_and_zero_provider(tmp_path):
    url = database_url("engagement_risk")
    migrate(url)
    keys = ServiceTokens(tmp_path/"public.pem",subject="insights-audit-service")
    app = create_app(keys.settings(connection=url,AI_INSIGHTS_ENGAGEMENT_KEY_ID=keys.kid))
    payload = context()
    headers = {"Authorization":"Bearer "+keys.token(changes={"tenant":payload["tenant_id"],"scope":"ai.engagement.analyze"}),
        "X-Correlation-Id":"engagement-risk-test","Idempotency-Key":"first"}
    async with app.router.lifespan_context(app):
        # Legacy qualitative analyses accept caller subject labels and retain their own key namespace.
        async with app.state.database.sessions() as session:
            execution = AiExecution(tenant_id=UUID(payload["tenant_id"]), capability="ENGAGEMENT_ANALYSIS", correlation_id="legacy-compatibility",
                status="SUCCEEDED", input_tokens=0, output_tokens=0, total_tokens=0)
            session.add(execution)
            await session.flush()
            session.add(AiEngagementAnalysis(tenant_id=UUID(payload["tenant_id"]), subject_type="engagement-risk-v1",
                external_subject_id=payload["company_id"], subject_version="legacy", execution_id=execution.id,
                idempotency_key="first", input_fingerprint="0"*64, context_fingerprint="1"*64,
                retrieved_chunk_count=1, prompt_key="engagement.analysis", prompt_version="1.0",
                engagement_level="UNKNOWN", rationale_text="Legacy qualitative analysis", rationale_sha256="2"*64))
            await session.commit()
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app),base_url="http://test") as client:
            path = "/internal/ai/engagement/risk"
            first, replay = await asyncio.gather(*(client.post(path,headers=headers,json=payload) for _ in range(2)))
            assert first.status_code == replay.status_code == 200
            a,b = first.json(),replay.json()
            assert {a["duplicate"],b["duplicate"]} == {False,True}
            assert a["analysis_id"] == b["analysis_id"] and a["calculated_at"] == b["calculated_at"]
            assert a["score"] == 20 and a["risk_level"] == "HIGH" and a["calculation_version"] == "engagement-risk-v1"
            changed = {**payload,"attended_events":2,"responded_surveys":2}
            assert (await client.post(path,headers=headers,json=changed)).status_code == 409
            for count,expected in [(0,"MEDIUM"),(2,"LOW")]:
                result = await client.post(path,headers={**headers,"Idempotency-Key":"new"+str(count)},json={**changed,"attended_events":count})
                assert result.status_code == 200 and result.json()["risk_level"] == expected
            earlier = datetime.fromisoformat(payload["window_end"])-timedelta(days=1)
            old = {**payload,"window_start":(earlier-timedelta(days=30)).isoformat(),"window_end":earlier.isoformat()}
            stale = await client.post(path,headers={**headers,"Idempotency-Key":"stale"},json=old)
            assert stale.status_code == 200 and stale.json()["duplicate"] and stale.json()["risk_level"] == "LOW"
            assert (await client.post(path,headers=headers,json={**payload,"tenant_id":str(uuid4())})).status_code == 403
            for claims in ({"tenant":str(uuid4())},{"scope":"insights.read"}):
                wrong = keys.token(changes={"tenant":payload["tenant_id"],"scope":"ai.engagement.analyze",**claims})
                assert (await client.post(path,headers={**headers,"Authorization":"Bearer "+wrong},json=payload)).status_code == 403
            assert (await client.post(path,headers={k:v for k,v in headers.items() if k!="Idempotency-Key"},json=payload)).status_code == 400
            assert (await client.post(path,headers=headers,json={**payload,"private_chat":"never allowed"})).status_code == 422
            async with app.state.database.sessions() as session:
                assert await session.scalar(select(func.count()).select_from(AiEngagementAnalysis)) == 4
                executions = (await session.scalars(select(AiExecution))).all()
                assert len(executions) == 4 and all(e.provider_id is None and e.model_id is None and e.total_tokens == 0 for e in executions)
