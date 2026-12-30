"""Main flow 6: care suggestions are written from one member's own figures."""
import json
from uuid import uuid4

import pytest

pytestmark = [pytest.mark.integration, pytest.mark.mf06]

FACTS = {"activities": [{"code": code, "count": count, "eligible": 4, "available": True} for code, count in
                        (("EVENTS_ATTENDED", 0), ("COMMUNITY_PARTICIPATIONS", 1), ("B2B_POSTS_PUBLISHED", 0), ("B2B_CONNECTIONS_MADE", 2))],
         "financial_read": False, "model_classification": {"result": "NEEDS_ATTENTION",
             "reasons": ["Hoạt động giảm so với kỳ trước."], "evaluated_at": "2026-12-01T00:00:00+00:00"}}


async def analyze(ai_host, tenant, **fields):
    return await ai_host.client.post("/internal/ai/engagement/analyze", headers=ai_host.headers(
        subject="insights-audit-service", tenant=str(tenant), scope="ai.engagement.analyze"), json={
            "tenant_id": str(tenant), "subject_type": "MEMBERSHIP_ASSESSMENT", "external_subject_id": str(uuid4()), "subject_version": "1",
            "interaction_summary": json.dumps(FACTS, ensure_ascii=False)} | fields)


async def care_tenant(ai_host):
    """No profile or document is stored: the member's own figures are enough."""
    return await ai_host.tenant(capability="ADVANCED_ANALYTICS")


async def test_care_suggestions_are_returned_with_the_facts_they_use(ai_host):
    response = await analyze(ai_host, await care_tenant(ai_host))

    assert response.status_code == 200, response.text
    assert response.json()["assessment"]["suggested_actions"] == ["Gọi điện hỏi thăm và mời hội viên tham gia sự kiện gần nhất."]
    asked = next(call for call in ai_host.models.calls if "messages" in call)
    assert "NEEDS_ATTENTION" in json.dumps(asked["messages"], ensure_ascii=False)
    assert response.json()["retrieved_chunk_count"] == 0
    assert not any("input" in call for call in ai_host.models.calls)  # Nothing was looked up.


async def test_a_caller_that_still_names_a_profile_gets_the_same_analysis(ai_host):
    """The insights service may be one release behind; the profile it names is not looked up."""
    response = await analyze(ai_host, await care_tenant(ai_host), retrieval_query="association company membership", top_k=5,
        source_types=["ASSOCIATION_PROFILE", "COMPANY_PUBLIC_PROFILE"], external_source_ids=[str(uuid4())])

    assert response.status_code == 200, response.text
    assert response.json()["retrieved_chunk_count"] == 0


async def test_another_subject_still_needs_something_to_look_up(ai_host):
    response = await analyze(ai_host, await care_tenant(ai_host), subject_type="COMPANY", interaction_summary="Hội viên ít tham gia.")

    assert response.status_code == 400 and response.json()["code"] == "AI_CONTEXT_INVALID_INPUT", response.text
    assert not ai_host.models.calls


async def test_a_figure_the_member_does_not_have_is_never_shown(ai_host):
    invented = {"observations": ["Hội viên đã tham gia 57 sự kiện trong kỳ này."],
                "suggested_actions": ["Cảm ơn hội viên vì đã tham gia 57 sự kiện."]}
    ai_host.models.care_outputs = [invented] * 5

    response = await analyze(ai_host, await care_tenant(ai_host))

    assert response.status_code >= 400 and response.json()["code"] == "AI_ENGAGEMENT_INVALID_RESPONSE", response.text
    assert "57 sự kiện" not in response.text
