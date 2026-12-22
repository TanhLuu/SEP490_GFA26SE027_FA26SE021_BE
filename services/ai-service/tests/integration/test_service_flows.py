import csv
import io
import json
from datetime import timedelta
from uuid import uuid4

import pytest
from sqlalchemy import func, select, text

from app.db.base import utc_now
from app.db.tenancy import tenant_scope
from app.features.engagement.renewal_dataset import COLUMNS
from app.models import AiContextDocument, AiContextEmbedding, AiExecution
from app.models.engagement_model import AiEngagementModel

pytestmark = pytest.mark.integration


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


async def model_count(host):
    async with host.database.sessions() as session:
        return await session.scalar(select(func.count()).select_from(AiEngagementModel))


def observed_csv(companies=200, observations=3):
    stream = io.StringIO(); writer = csv.DictWriter(stream, fieldnames=COLUMNS); writer.writeheader()
    for i in range(companies):
        for month in range(observations):
            activity = 0 if i % 2 else 5
            writer.writerow(dict(company_key=f"company-{i}", events_attended=activity, community_participations=activity,
                b2b_posts_published=activity, b2b_connections_made=activity, previous_total=10, days_to_term_end=30,
                non_renewal=i % 2, observed_on=f"2026-{month+1:02d}-15", outcome_source="PAID_MEMBERSHIP_TERMS_V1"))
    return stream.getvalue()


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


async def test_signed_tenant_cannot_be_replaced_by_the_request_body(ai_host):
    a = await ai_host.tenant(); b = await ai_host.tenant(); document = await ai_host.document(b)
    ai_host.models.calls.clear()
    response = await ai_host.ask(b, [document], headers=ai_host.headers(a))
    assert response.status_code == 403 and response.json()["code"] == "AI_AUTH_CALLER_FORBIDDEN"
    assert not ai_host.models.calls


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


@pytest.mark.parametrize("source", ["SYNTHETIC", "OBSERVED"])
async def test_supported_training_source_persists_real_trained_model(ai_host, source):
    actor = str(uuid4())
    body = {"source": source, "actor_account_id": actor, "parameters": {"companies": 200, "observations_per_company": 3}}
    if source == "OBSERVED":
        body["csv"] = observed_csv()
    response = await ai_host.client.post("/internal/ai/admin/engagement-models/train", json=body,
        headers=ai_host.headers(subject="platform-tenant-service"))
    assert response.status_code == 200, response.text
    model = response.json()
    assert model["source"] == source and model["synthetic"] == (source == "SYNTHETIC")
    assert model["training_rows"] >= 100 and model["created_by_account_id"] == actor
    assert "validation" in model["metrics"]
    if source == "SYNTHETIC":
        assert model["parameters"]["synthetic_cohort_version"] == 3
        cv = model["metrics"]["cross_validation"]
        assert 3 <= cv["folds"] <= 5 and 0 <= cv["auc"] <= 1
        # Of the 600 generated observations, three only have incoming connections.
        assert model["parameters"]["input_rows"] == 600
        assert model["parameters"]["unscorable_rows"] == 3
        assert model["training_rows"] == 597
        assert sum(part["rows"] for part in model["metrics"]["data"].values()) == 597
    else:
        assert "synthetic_cohort_version" not in model["parameters"]
    assert await model_count(ai_host) == 1 and not ai_host.models.calls
    async with ai_host.database.sessions() as session:
        row = await session.get(AiEngagementModel, model["id"])
        assert row.model_artifact and row.metrics


async def test_activated_model_classifies_activity_and_missing_signals_without_provider(ai_host):
    tenant = await ai_host.tenant(capability="ADVANCED_ANALYTICS")
    subjects = [str(uuid4()) for _ in range(3)]
    body = {"tenant_id": str(tenant), "threshold": 0.5, "members": [
        {"subject_id": subjects[0], "events_attended": 12, "community_participations": 8,
         "b2b_posts_published": 10, "b2b_connections_made": 6, "previous_total": 8, "days_to_term_end": 360},
        {"subject_id": subjects[1], "events_attended": 0, "community_participations": 0,
         "b2b_posts_published": 0, "b2b_connections_made": 0, "previous_total": 17, "days_to_term_end": 6},
        {"subject_id": subjects[2], "events_attended": None, "community_participations": None,
         "b2b_posts_published": None, "b2b_connections_made": None, "previous_total": 0, "days_to_term_end": 6},
    ]}

    async def classify():
        return await ai_host.client.post("/internal/ai/engagement/classify", json=body,
            headers=ai_host.headers(subject="insights-audit-service", tenant=str(tenant), scope="ai.engagement.classify"))

    unavailable = await classify()
    assert unavailable.status_code == 503, unavailable.text
    assert unavailable.json()["code"] == "AI_ENGAGEMENT_MODEL_UNAVAILABLE"

    trained = await ai_host.client.post("/internal/ai/admin/engagement-models/train",
        json={"source": "SYNTHETIC", "activate": True, "actor_account_id": str(uuid4()),
              "parameters": {"companies": 200, "observations_per_company": 3, "seed": 7}},
        headers=ai_host.headers(subject="platform-tenant-service"))
    assert trained.status_code == 200, trained.text
    assert trained.json()["is_active"]

    response = await classify()
    assert response.status_code == 200, response.text
    result = response.json()
    assert result["model"]["model_version"] == trained.json()["model_version"]
    assert result["model"]["synthetic"] and result["model"]["applied_threshold"] == 0.5
    assert [item["subject_id"] for item in result["members"]] == subjects
    active, quiet, missing = result["members"]
    assert active["classification"] == "NORMAL" and active["probability"] < 0.5
    assert quiet["classification"] == "NEEDS_ATTENTION" and quiet["probability"] >= 0.5
    assert (missing["classification"], missing["probability"], missing["reasons"]) == ("INSUFFICIENT_DATA", None, [])
    assert not ai_host.models.calls


@pytest.mark.parametrize("source", ["SYNTHETIC", "OBSERVED"])
async def test_insufficient_training_data_returns_domain_error_and_writes_nothing(ai_host, source):
    body = {"source": source, "actor_account_id": str(uuid4()), "parameters": {"companies": 50, "observations_per_company": 1}}
    if source == "OBSERVED":
        body["csv"] = observed_csv(companies=1, observations=1)
    response = await ai_host.client.post("/internal/ai/admin/engagement-models/train", json=body,
        headers=ai_host.headers(subject="platform-tenant-service"))
    assert response.status_code == 400 and response.json()["code"] == "AI_ENGAGEMENT_INVALID_INPUT", response.text
    assert await model_count(ai_host) == 0 and not ai_host.models.calls


async def test_unsupported_training_source_is_rejected_before_any_write(ai_host):
    response = await ai_host.client.post("/internal/ai/admin/engagement-models/train", json={"source": "CSV", "actor_account_id": str(uuid4())},
        headers=ai_host.headers(subject="platform-tenant-service"))
    assert response.status_code == 422 and response.json()["code"] == "AI_INVALID_REQUEST"
    assert await model_count(ai_host) == 0 and not ai_host.models.calls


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
