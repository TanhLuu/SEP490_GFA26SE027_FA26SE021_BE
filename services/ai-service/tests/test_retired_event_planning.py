"""Retired entry points must disappear while remaining AI contracts stay available."""
import httpx

from app.main import create_app
from app.grpc_gen import ai_service_pb2
from app.prompts.registry import PROMPTS
from service_tokens import ServiceTokens


async def test_retired_planning_rest_and_rpc_are_absent_and_shared_ai_survives(tmp_path):
    keys = ServiceTokens(tmp_path / "public.pem")
    app = create_app(keys.settings())
    async with app.router.lifespan_context(app):
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
            document = (await client.get("/swagger/v1/swagger.json")).json()
            assert "/internal/ai/events/plan" not in document["paths"]
            assert "/internal/ai/assistant/answer" in document["paths"]
            assert "/internal/ai/recommendations" in document["paths"]
            assert not any("EventPlan" in name for name in document["components"]["schemas"])
            result = await client.post("/internal/ai/events/plan", json={}, headers={
                "Authorization": "Bearer " + keys.token(), "X-Correlation-Id": "retired-feature"})
            assert result.status_code == 404
    assert "event.planning" not in PROMPTS
    assert {"SyncEntitlements", "SyncCompanyMembership"} == set(
        ai_service_pb2.DESCRIPTOR.services_by_name["AiInternalService"].methods_by_name)
