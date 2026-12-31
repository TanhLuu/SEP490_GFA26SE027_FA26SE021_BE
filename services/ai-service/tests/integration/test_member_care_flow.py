"""Main flow 6: care suggestions are written from one member's own figures."""
import json
from uuid import uuid4

import pytest

pytestmark = [pytest.mark.integration, pytest.mark.mf06]

FACTS = {"activities": [{"code": code, "count": count, "eligible": 4, "available": True} for code, count in
                        (("EVENTS_ATTENDED", 0), ("COMMUNITY_PARTICIPATIONS", 1), ("B2B_POSTS_PUBLISHED", 0), ("B2B_CONNECTIONS_MADE", 2))],
         "financial_read": False, "company_name": "Công ty Minh Bạch", "model_classification": {"result": "NEEDS_ATTENTION",
             "reasons": ["Hoạt động giảm so với kỳ trước."], "evaluated_at": "2026-12-01T00:00:00+00:00"},
         "care": {"insights": ["Hội viên vẫn giao thương nhưng không góp mặt ở hoạt động chung của hiệp hội"],
             "focus": [{"topic": "EVENTS", "situation": "tháng trước dự 2 sự kiện nhưng 30 ngày qua không dự sự kiện nào",
                 "action": "Gửi lời mời riêng dự sự kiện “Gặp mặt đầu xuân” ngày 07/01/2027", "occasion": "Gặp mặt đầu xuân"}]}}
SUGGESTION = "Gửi lời mời riêng dự sự kiện “Gặp mặt đầu xuân” ngày 07/01/2027, vì tháng trước dự 2 sự kiện nhưng 30 ngày qua không dự sự kiện nào."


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
    assert response.json()["assessment"]["suggested_actions"] == [SUGGESTION]
    asked = next(call for call in ai_host.models.calls if "messages" in call)
    assert "Gặp mặt đầu xuân" in asked["messages"][-1]["content"]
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
    ai_host.models.care_outputs = [{"observations": ["Hội viên đã tham gia 57 sự kiện trong kỳ này."],
        "suggested_actions": [{"action": "Cảm ơn hội viên vì đã tham gia 57 sự kiện", "reason": "hội viên đã dự 57 sự kiện"}]}]

    response = await analyze(ai_host, await care_tenant(ai_host))

    assert response.status_code == 200, response.text
    assert response.json()["assessment"] == {"observations": [FACTS["care"]["insights"][0] + "."], "suggested_actions": [SUGGESTION]}


async def test_an_answer_with_missing_points_is_refused(ai_host):
    ai_host.models.care_outputs = [{"observations": [], "suggested_actions": []}] * 5

    response = await analyze(ai_host, await care_tenant(ai_host))

    assert response.status_code >= 400 and response.json()["code"] == "AI_ENGAGEMENT_INVALID_RESPONSE", response.text


async def test_figures_without_care_points_are_refused_before_the_model(ai_host):
    facts = {key: value for key, value in FACTS.items() if key != "care"}

    response = await analyze(ai_host, await care_tenant(ai_host), interaction_summary=json.dumps(facts, ensure_ascii=False))

    assert response.status_code == 400 and response.json()["code"] == "AI_ENGAGEMENT_INVALID_INPUT", response.text
    assert not ai_host.models.calls
