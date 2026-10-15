"""The supported risk HTTP boundary must reject bad calls before touching persistence."""
from datetime import datetime, timedelta, timezone
from decimal import Decimal
from types import SimpleNamespace
from unittest.mock import AsyncMock, MagicMock
from uuid import uuid4

import httpx
import pytest

from app.grpc_gen import ai_service_pb2
from app.main import create_app
from app.services.errors import ErrorCode, ExecutionError
from service_tokens import ServiceTokens

PATH = "/internal/ai/engagement/risk/v2"


def payload():
    end = datetime.now(timezone.utc) - timedelta(seconds=1)
    return dict(tenant_id=str(uuid4()), company_id=str(uuid4()), membership_id=str(uuid4()),
        window_start=(end - timedelta(days=30)).isoformat(), window_end=end.isoformat(), captured_at=end.isoformat(),
        policy_version="activity-v3:platform:1", base_score="0", low_threshold="70", medium_threshold="40",
        signals=[dict(code="EVENTS_ATTENDED", label="Events attended", value="1", weight="10", cap="3",
            direction="POSITIVE", available=True)])


def harness(tmp_path, monkeypatch):
    tokens = ServiceTokens(tmp_path / "public.pem", subject="insights-audit-service")
    app = create_app(tokens.settings(AI_INSIGHTS_ENGAGEMENT_KEY_ID=tokens.kid))
    # Do not enter app lifespan: no database engine, workers or model provider is started.
    app.state.database = MagicMock()
    handle = AsyncMock(return_value=dict(score=Decimal("33.33"), risk_level="HIGH",
        available_points=Decimal("30"), calculation_version="engagement-risk-v3", duplicate=False))
    factory = MagicMock(return_value=SimpleNamespace(handle=handle))
    monkeypatch.setattr("app.api.routes.integration.AnalyzeRiskCommandHandler", factory)
    body = payload()
    claims = {"tenant": body["tenant_id"], "company_id": body["company_id"], "scope": "ai.engagement.analyze"}
    return tokens, app, handle, factory, body, claims


@pytest.mark.parametrize("fault, expected", [
    ("scope", 403), ("tenant_claim", 403), ("tenant_body", 403), ("company", 403),
    ("subject", 403), ("kid", 401), ("idempotency", 400), ("correlation", 400),
    ("private_chat", 422), ("body_headers", 422),
])
async def test_risk_scope_tenant_company_and_strict_headers_reject_before_handler(tmp_path, monkeypatch, fault, expected):
    tokens, app, handle, factory, body, claims = harness(tmp_path, monkeypatch)
    if fault == "scope": claims.pop("scope")
    if fault == "tenant_claim": claims["tenant"] = str(uuid4())
    if fault == "tenant_body": body["tenant_id"] = str(uuid4())
    if fault == "company": claims["company_id"] = str(uuid4())
    if fault == "subject": claims.update(sub="other-service", service="other-service")
    if fault == "private_chat": body["private_chat"] = "Rejected extra content"
    if fault == "body_headers": body["idempotency_key"] = "different"
    headers = {"Authorization": "Bearer " + tokens.token(changes=claims, headers={"kid": "unknown"} if fault == "kid" else None),
        "X-Correlation-Id": "risk-boundary", "Idempotency-Key": "same-operation"}
    if fault == "idempotency": headers.pop("Idempotency-Key")
    if fault == "correlation": headers.pop("X-Correlation-Id")
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
        result = await client.post(PATH, headers=headers, json=body)
    assert result.status_code == expected
    factory.assert_not_called()
    handle.assert_not_awaited()
    assert "Rejected extra content" not in result.text


@pytest.mark.parametrize("company_claim", [True, False])
async def test_risk_http_preserves_correlation_idempotency_and_application_conflicts(tmp_path, monkeypatch, company_claim):
    tokens, app, handle, factory, body, claims = harness(tmp_path, monkeypatch)
    if not company_claim:
        claims.pop("company_id")
    headers = {"Authorization": "Bearer " + tokens.token(changes=claims),
        "X-Correlation-Id": "risk-boundary", "Idempotency-Key": "same-operation"}
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
        result = await client.post(PATH, headers=headers, json=body)
        assert result.status_code == 200
        assert result.headers["X-Correlation-Id"] == "risk-boundary"
        assert result.json()["calculation_version"] == "engagement-risk-v3"
        command = handle.await_args.args[0]
        assert command.idempotency_key == "same-operation" and command.correlation_id == "risk-boundary"
        assert str(command.body.company_id) == body["company_id"]
        handle.side_effect = ExecutionError(ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT)
        conflict = await client.post(PATH, headers=headers, json=body)
        assert conflict.status_code == 409
        assert conflict.json()["code"] == "AI_ENGAGEMENT_IDEMPOTENCY_CONFLICT"


def test_obsolete_v1_risk_transports_are_not_registered(tmp_path):
    tokens = ServiceTokens(tmp_path / "public.pem", subject="insights-audit-service")
    app = create_app(tokens.settings(AI_INSIGHTS_ENGAGEMENT_KEY_ID=tokens.kid))
    assert "/internal/ai/engagement/risk" not in app.openapi()["paths"]
    assert PATH in app.openapi()["paths"]
    service = ai_service_pb2.DESCRIPTOR.services_by_name["AiInternalService"]
    assert "AnalyzeEngagementRisk" not in service.methods_by_name
    assert "AnalyzeEngagementRiskRequest" not in ai_service_pb2.DESCRIPTOR.message_types_by_name
