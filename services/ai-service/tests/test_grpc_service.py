"""Actual grpc.aio rejection must abort before a handler or database is reached."""
from datetime import datetime, timedelta, timezone
from pathlib import Path
from types import SimpleNamespace
from uuid import uuid4
from unittest.mock import AsyncMock, MagicMock
import subprocess
import sys

import grpc
import pytest
from cryptography.hazmat.primitives.asymmetric import rsa
from app.auth.service_jwt import ServiceJwtVerifier
from app.grpc_server import AiInternalServicer
from app.grpc_gen import ai_service_pb2 as pb, ai_service_pb2_grpc as rpc
from app.services.errors import ErrorCode, ExecutionError
from service_tokens import ServiceTokens


async def invoke(settings, tokens, method, request, metadata):
    server = grpc.aio.server()
    rpc.add_AiInternalServiceServicer_to_server(AiInternalServicer(MagicMock(), settings, ServiceJwtVerifier.from_settings(settings)), server)
    port = server.add_insecure_port("127.0.0.1:0")
    await server.start()
    try:
        async with grpc.aio.insecure_channel(f"127.0.0.1:{port}") as channel:
            return await getattr(rpc.AiInternalServiceStub(channel), method)(request, metadata=metadata, timeout=3)
    finally:
        await server.stop(0)


def entitlement():
    return pb.SyncEntitlementsRequest(tenant_id=str(uuid4()), capability_code="AI_ACCESS", is_entitled=False,
        source_revision=1, source_evaluated_at=datetime.now(timezone.utc).isoformat())


@pytest.mark.parametrize("fault", ["missing", "bearer", "signature", "issuer", "audience", "kid", "expired", "caller", "duplicate", "correlation"])
async def test_entitlement_auth_rejection_never_reaches_handler(tmp_path, monkeypatch, fault):
    tokens = ServiceTokens(tmp_path / "key.pem", subject="platform-tenant-service")
    settings = tokens.settings(AI_PLATFORM_ENTITLEMENT_KEY_ID=tokens.kid)
    changes = {"issuer": {"iss": "wrong"}, "audience": {"aud": "wrong"},
        "caller": {"sub": "other-service", "service": "other-service"},
        "expired": {"iat": 1, "nbf": 1, "exp": 121}}.get(fault, {})
    token = tokens.token(changes=changes, headers={"kid":"unknown"} if fault == "kid" else None,
        signer=rsa.generate_private_key(public_exponent=65537, key_size=2048) if fault == "signature" else None)
    metadata = [("authorization", "Bearer " + token), ("x-correlation-id", str(uuid4()))]
    if fault == "missing": metadata = metadata[1:]
    if fault == "bearer": metadata[0] = ("authorization", "Basic " + token)
    if fault == "duplicate": metadata.append(metadata[0])
    if fault == "correlation": metadata = metadata[:1]
    handler = MagicMock()
    monkeypatch.setattr("app.grpc_server.SyncEntitlementCommandHandler", handler)
    with pytest.raises(grpc.aio.AioRpcError) as error:
        await invoke(settings, tokens, "SyncEntitlements", entitlement(), metadata)
    assert error.value.code() in (grpc.StatusCode.UNAUTHENTICATED, grpc.StatusCode.PERMISSION_DENIED, grpc.StatusCode.INVALID_ARGUMENT)
    handler.assert_not_called()


async def test_valid_entitlement_reaches_shared_handler_and_conflict_does_not_become_unavailable(tmp_path, monkeypatch):
    tokens = ServiceTokens(tmp_path / "key.pem", subject="platform-tenant-service")
    settings = tokens.settings(AI_PLATFORM_ENTITLEMENT_KEY_ID=tokens.kid)
    handle = AsyncMock()
    monkeypatch.setattr("app.grpc_server.SyncEntitlementCommandHandler", lambda *_: SimpleNamespace(handle=handle))
    metadata = [("authorization", "Bearer " + tokens.token()), ("x-correlation-id", str(uuid4()))]
    request = entitlement()
    result = await invoke(settings, tokens, "SyncEntitlements", request, metadata)
    assert result.success
    assert handle.await_args.args[0].body.tenant_id == __import__("uuid").UUID(request.tenant_id)
    handle.side_effect = ExecutionError(ErrorCode.ENTITLEMENT_SOURCE_CONFLICT)
    with pytest.raises(grpc.aio.AioRpcError) as error:
        await invoke(settings, tokens, "SyncEntitlements", request, metadata)
    assert error.value.code() == grpc.StatusCode.FAILED_PRECONDITION


@pytest.mark.parametrize("fault", [None, "scope", "tenant", "company", "body_headers"])
async def test_insights_scope_tenant_company_and_idempotency_are_bound(tmp_path, monkeypatch, fault):
    tokens = ServiceTokens(tmp_path / "key.pem", subject="insights-audit-service")
    settings = tokens.settings(AI_INSIGHTS_ENGAGEMENT_KEY_ID=tokens.kid)
    tenant, company, member = uuid4(), uuid4(), uuid4()
    now = datetime.now(timezone.utc)
    request = pb.AnalyzeEngagementRiskRequest(tenant_id=str(tenant), company_id=str(company), membership_id=str(member),
        membership_active=True, attended_events=2, responded_surveys=3, window_start=(now-timedelta(days=30)).isoformat(),
        window_end=now.isoformat(), membership_captured_at=now.isoformat(), activity_captured_at=now.isoformat())
    claims = {"scope":"ai.engagement.analyze", "tenant":str(tenant), "company_id":str(company)}
    if fault == "scope": claims.pop("scope")
    if fault == "tenant": claims["tenant"] = str(uuid4())
    if fault == "company": claims["company_id"] = str(uuid4())
    if fault == "body_headers": request.idempotency_key = "different"
    handle = AsyncMock(return_value=SimpleNamespace(tenant_id=tenant, company_id=company, membership_id=member, score=80,
        risk_level="LOW", explanation_summary="Controlled metadata", calculated_at=now, calculation_version="engagement-risk-v1",
        analysis_id=uuid4(), duplicate=False))
    factory = MagicMock(return_value=SimpleNamespace(handle=handle))
    monkeypatch.setattr("app.grpc_server.AnalyzeRiskCommandHandler", factory)
    metadata = [("authorization", "Bearer " + tokens.token(changes=claims)), ("x-correlation-id", str(uuid4())), ("idempotency-key", "stable-request")]
    if fault:
        with pytest.raises(grpc.aio.AioRpcError) as error:
            await invoke(settings, tokens, "AnalyzeEngagementRisk", request, metadata)
        assert error.value.code() in (grpc.StatusCode.PERMISSION_DENIED, grpc.StatusCode.INVALID_ARGUMENT)
        factory.assert_not_called()
    else:
        result = await invoke(settings, tokens, "AnalyzeEngagementRisk", request, metadata)
        assert result.tenant_id == str(tenant) and result.company_id == str(company)
        assert handle.await_args.args[0].idempotency_key == "stable-request"


async def test_company_sync_uses_company_identity_and_existing_projection(tmp_path, monkeypatch):
    tokens = ServiceTokens(tmp_path / "key.pem", subject="company-membership-service")
    settings = tokens.settings()
    handle = AsyncMock()
    monkeypatch.setattr("app.grpc_server.SyncCompanyMembershipCommandHandler", lambda *_: SimpleNamespace(handle=handle))
    request = pb.SyncCompanyMembershipRequest(tenant_id=str(uuid4()), company_id=str(uuid4()), membership_id=str(uuid4()),
        company_version=1, membership_version=1, eligible=False)
    result = await invoke(settings, tokens, "SyncCompanyMembership", request,
        [("authorization", "Bearer " + tokens.token()), ("x-correlation-id", str(uuid4()))])
    assert result.success
    handle.assert_awaited_once()


def test_generated_files_are_exactly_reproducible_from_authoritative_proto(tmp_path):
    service = Path(__file__).resolve().parents[1]
    subprocess.run([sys.executable, str(service / "scripts/generate_grpc.py"), str(tmp_path)], check=True)
    for name in ("ai_service_pb2.py", "ai_service_pb2_grpc.py"):
        assert (tmp_path / "app/grpc_gen" / name).read_bytes() == (service / "app/grpc_gen" / name).read_bytes()
    assert set(pb.ProposeEventPlanResponse.DESCRIPTOR.fields_by_name) >= {"agenda", "target_audience", "prompt_key", "prompt_version", "advisory", "human_review_required"}


async def test_event_planning_preserves_strict_advisory_proposal_and_idempotency(tmp_path, monkeypatch):
    from app.schemas.event_planning import EventPlanProposal, EventPlanningResponse
    tokens = ServiceTokens(tmp_path / "key.pem", subject="community-event-service")
    settings = tokens.settings()
    proposal = EventPlanProposal(title="Controlled proposal", summary="Reviewed proposal", recommended_topics=["Topic"],
        agenda=[{"title":"Welcome", "duration_minutes":15}], target_audience=[{"segment":"Members", "reason":"Relevant"}],
        planning_checklist=["Review"], risks=["Review capacity"], rationale="Controlled rationale")
    response = EventPlanningResponse(execution_id=uuid4(), status="SUCCEEDED", duplicate=False, proposal=proposal)
    handle = AsyncMock(return_value=response)
    monkeypatch.setattr("app.grpc_server.PlanEventCommandHandler", lambda *_: SimpleNamespace(handle=handle))
    metadata = [("authorization", "Bearer " + tokens.token()), ("x-correlation-id", str(uuid4())), ("idempotency-key", "same-operation")]
    request = pb.ProposeEventPlanRequest(tenant_id=str(uuid4()), objective="Controlled planning")
    result = await invoke(settings, tokens, "ProposeEventPlan", request, metadata)
    assert result.prompt_key == "event.planning" and result.prompt_version == "v1"
    assert result.advisory and result.human_review_required and result.agenda[0].duration_minutes == 15
    assert result.target_audience[0].reason == "Relevant"
    assert handle.await_args.args[0].body.expected_attendees is None
    assert handle.await_args.args[0].idempotency_key == "same-operation"
    request.expected_attendees = 0
    handle.reset_mock()
    with pytest.raises(grpc.aio.AioRpcError) as error:
        await invoke(settings, tokens, "ProposeEventPlan", request, metadata)
    assert error.value.code() == grpc.StatusCode.INVALID_ARGUMENT
    handle.assert_not_awaited()
