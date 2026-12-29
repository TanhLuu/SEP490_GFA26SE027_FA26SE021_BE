import json
from datetime import timedelta
from uuid import uuid4

import pytest
from sqlalchemy import func, select, text

from app.db.base import utc_now
from app.db.tenancy import tenant_scope
from app.models import AiContextDocument, AiContextEmbedding, AiExecution

pytestmark = pytest.mark.integration


@pytest.mark.mf05
async def test_expired_legacy_chat_lease_refreshes_on_same_plan(ai_host):
    from app.features.entitlement.schemas import EntitlementSnapshot
    from app.features.entitlement.service import EntitlementProjection, require_entitlement

    tenant = await ai_host.tenant()
    now = utc_now()
    with tenant_scope(tenant):
        async with ai_host.database.sessions.begin() as session:
            old = await require_entitlement(session, tenant, capability="AI_ACCESS")
            plan = old.source_plan_version_id
            subscription = old.source_subscription_id
            old.effective_until = now - timedelta(seconds=1)
        lease = EntitlementSnapshot(
            tenant_id=tenant, capability_code="AI_ACCESS", is_entitled=True,
            effective_from=now, effective_until=now + timedelta(minutes=2),
            source_plan_version_id=plan, source_subscription_id=subscription,
            source_revision=2, source_evaluated_at=now)
        assert (await EntitlementProjection(ai_host.database).ingest(lease))["status"] == "APPLIED"
        async with ai_host.database.sessions.begin() as session:
            current = await require_entitlement(session, tenant, capability="AI_ACCESS")
            assert current.ai_usage_limits is None and current.source_revision == 2


@pytest.mark.mf05
async def test_assistant_reads_selected_documents_and_returns_source_citations(ai_host):
    tenant = await ai_host.tenant(); other_tenant = await ai_host.tenant()
    selected = await ai_host.document(tenant)
    hidden = await ai_host.document(tenant, "The annual membership fee is 99000000 VND.", title="Unselected policy")
    await ai_host.document(other_tenant, "The annual membership fee is 88000000 VND.", external_id=selected, title="Foreign policy")
    ai_host.models.calls.clear()
    response = await ai_host.ask(tenant, [selected, hidden], [selected])
    assert response.status_code == 200, response.text
    body = response.json()
    assert "2000000" in body["content"]
    assert body["status"] == "SUCCEEDED" and not body["no_evidence"]
    assert body["citations"] and {c["external_document_id"] for c in body["citations"]} == {selected}
    assert "99000000" not in json.dumps(ai_host.models.calls) and "88000000" not in json.dumps(ai_host.models.calls)
    assert any("input" in call for call in ai_host.models.calls), "Real retrieval must invoke the fake embedding HTTP provider"
    assert any("sections" in call.get("response_format", {}).get("json_schema", {}).get("schema", {}).get("properties", {}) for call in ai_host.models.calls)
    with tenant_scope(tenant):
        async with ai_host.database.sessions() as session:
            execution = await session.get(AiExecution, body["execution_id"])
            assert execution.status == "SUCCEEDED" and execution.context_fingerprint
            assert await session.scalar(select(func.count()).select_from(AiContextEmbedding)) >= 2


@pytest.mark.mf05
async def test_signed_tenant_cannot_be_replaced_by_the_request_body(ai_host):
    a = await ai_host.tenant(); b = await ai_host.tenant(); document = await ai_host.document(b)
    ai_host.models.calls.clear()
    response = await ai_host.ask(b, [document], headers=ai_host.headers(a))
    assert response.status_code == 403 and response.json()["code"] == "AI_AUTH_CALLER_FORBIDDEN"
    assert not ai_host.models.calls


@pytest.mark.mf06
async def test_monthly_analysis_quota_exhausted_rejects_without_new_analysis_or_provider_call(ai_host):
    # Current product allowance counts engagement analyses, not chat questions.
    tenant = await ai_host.tenant(capability="ADVANCED_ANALYTICS", analyses=1)
    await ai_host.document(tenant, text="The annual membership fee is 2000000 VND.",
                           index=False, source_type="ENGAGEMENT_GUIDANCE")
    now = utc_now()
    with tenant_scope(tenant):
        async with ai_host.database.sessions.begin() as session:
            session.add(AiExecution(tenant_id=tenant, capability="engagement.analysis", correlation_id=str(uuid4()),
                status="SUCCEEDED", resolution_kind="PROVIDER", started_at=now-timedelta(seconds=2), completed_at=now))
    ai_host.models.calls.clear()
    response = await ai_host.client.post("/internal/ai/engagement/analyze", headers=ai_host.headers(subject="insights-audit-service",
        tenant=str(tenant), scope="ai.engagement.analyze"), json={"tenant_id": str(tenant), "retrieval_query": "annual membership fee",
        "source_types": ["ENGAGEMENT_GUIDANCE"], "subject_type": "COMPANY", "external_subject_id": str(uuid4()), "subject_version": "1",
        "interaction_summary": "Member activity is low and the renewal date is approaching."})
    assert response.status_code == 429 and response.json()["code"] == "AI_ANALYSIS_LIMIT_REACHED", response.text
    assert not ai_host.models.calls
    with tenant_scope(tenant):
        async with ai_host.database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiExecution)) == 1


@pytest.mark.mf06
async def test_shipped_model_classifies_activity_and_missing_signals_without_provider(ai_host):
    tenant = await ai_host.tenant(capability="ADVANCED_ANALYTICS")
    subjects = [str(uuid4()) for _ in range(3)]
    body = {"tenant_id": str(tenant), "members": [
        {"subject_id": subjects[0], "events_attended": 12, "community_participations": 8,
         "b2b_posts_published": 10, "b2b_connections_made": 6, "previous_total": 8, "days_to_term_end": 360},
        {"subject_id": subjects[1], "events_attended": 0, "community_participations": 0,
         "b2b_posts_published": 0, "b2b_connections_made": 0, "previous_total": 17, "days_to_term_end": 6},
        {"subject_id": subjects[2], "events_attended": None, "community_participations": None,
         "b2b_posts_published": None, "b2b_connections_made": None, "previous_total": 0, "days_to_term_end": 6},
    ]}

    response = await ai_host.client.post("/internal/ai/engagement/classify", json=body,
        headers=ai_host.headers(subject="insights-audit-service", tenant=str(tenant), scope="ai.engagement.classify"))
    assert response.status_code == 200, response.text
    shipped = await ai_host.client.get("/internal/ai/admin/engagement-model", headers=ai_host.headers(subject="platform-tenant-service"))
    assert shipped.status_code == 200, shipped.text

    result = response.json()
    assert result["model"]["model_version"] == shipped.json()["model_version"]
    threshold = shipped.json()["threshold"]
    assert result["model"]["synthetic"] and result["model"]["threshold"] == threshold
    assert [item["subject_id"] for item in result["members"]] == subjects
    active, quiet, missing = result["members"]
    assert active["classification"] == "NORMAL" and active["probability"] < threshold
    assert quiet["classification"] == "NEEDS_ATTENTION" and quiet["probability"] >= threshold
    assert (missing["classification"], missing["probability"], missing["reasons"]) == ("INSUFFICIENT_DATA", None, [])
    assert not ai_host.models.calls


@pytest.mark.mf05
async def test_tenant_schema_switch_reads_only_its_own_documents_without_sql_filter(ai_host):
    a = await ai_host.tenant(); b = await ai_host.tenant(); identity = str(uuid4())
    await ai_host.document(a, external_id=identity); await ai_host.document(b, external_id=identity, text="Foreign policy.")
    for tenant in (a, b):
        with tenant_scope(tenant):
            async with ai_host.database.sessions() as session:
                assert not await session.scalar(text("SELECT rolsuper OR rolbypassrls FROM pg_roles WHERE rolname=current_user"))
                assert (await session.scalars(text("SELECT tenant_id FROM ai_context_sources"))).all() == [tenant]
                assert await session.scalar(select(func.count()).select_from(AiContextDocument)) == 1
                assert await session.scalar(text("SELECT current_schema()")) == "t_" + tenant.hex
