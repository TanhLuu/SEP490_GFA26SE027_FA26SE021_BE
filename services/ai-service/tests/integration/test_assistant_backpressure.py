import asyncio
from uuid import uuid4
from unittest.mock import AsyncMock

import pytest
from asyncpg import TooManyConnectionsError

from app.features.assistant.service import GroundedAssistantService

pytestmark = [pytest.mark.integration, pytest.mark.mf05]


async def test_database_saturation_is_a_safe_temporary_failure(ai_host, monkeypatch):
    tenant = await ai_host.tenant()
    monkeypatch.setattr(GroundedAssistantService, '_answer', AsyncMock(
        side_effect=TooManyConnectionsError('private database diagnostics')))
    response = await ai_host.client.post('/internal/ai/assistant/answer', headers=ai_host.headers(tenant), json={
        'tenant_id': str(tenant), 'user_message': 'Hội phí bao nhiêu?', 'retrieval_query': 'Hội phí bao nhiêu?',
        'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': []})
    assert response.status_code == 503
    assert response.json()['code'] == 'AI_PERSISTENCE_UNAVAILABLE'
    assert 'private' not in response.text


async def test_retry_after_lost_response_replays_same_answer_once(ai_host):
    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant)
    actor = str(uuid4())
    created = await ai_host.client.post("/internal/ai/conversations", headers=ai_host.headers(tenant),
        json={"tenant_id": str(tenant), "external_actor_id": actor})
    question = "Hội phí hằng năm là bao nhiêu?"
    body = dict(tenant_id=str(tenant), external_actor_id=actor,
                conversation_id=created.json()["conversation_id"], user_message=question,
                retrieval_query=question, source_types=["ASSOCIATION_DOCUMENT"], association_document_ids=[document])
    key = str(uuid4())

    async def send():
        headers = ai_host.headers(tenant)
        headers["Idempotency-Key"] = key
        return await ai_host.client.post("/internal/ai/assistant/answer", headers=headers, json=body)

    first = await send()
    assert first.status_code == 200, first.text
    calls = len(ai_host.models.calls)
    expected = first.json()
    assert expected["citations"] and not expected["no_evidence"]
    retries = await asyncio.gather(*(send() for _ in range(8)))
    for response in retries:
        assert response.status_code == 200, response.text
        data = response.json()
        assert data["duplicate"] and data["content"] == expected["content"]
        assert data["citations"] == expected["citations"]
    assert len(ai_host.models.calls) == calls


async def test_parallel_same_document_id_and_question_keep_each_associations_values(ai_host):
    shared_id = str(uuid4())
    question = "Tại kho 122, hàng được giữ trong bao lâu và khi cháy thì phải sơ tán trong bao nhiêu phút?"
    entries = []
    for index in range(5):
        tenant = await ai_host.tenant()
        text = (f"Kho 122 lưu hàng trong {41 + index} giờ. Khi cháy, phải sơ tán trong {15 + index} phút.\n\n"
                "Kho 123 lưu hàng trong 80 giờ. Khi cháy, phải sơ tán trong 30 phút.")
        await ai_host.document(tenant, text, external_id=shared_id, title="Quy định kho")
        for actor in range(3):
            created = await ai_host.client.post("/internal/ai/conversations", headers=ai_host.headers(tenant),
                json={"tenant_id": str(tenant), "external_actor_id": str(actor)})
            entries.append((tenant, str(actor), created.json()["conversation_id"], text.splitlines()[0]))

    async def ask(tenant, actor, conversation, expected):
        response = await ai_host.client.post("/internal/ai/assistant/answer", headers=ai_host.headers(tenant),
            json=dict(tenant_id=str(tenant), external_actor_id=actor, conversation_id=conversation,
                      user_message=question, retrieval_query=question, source_types=["ASSOCIATION_DOCUMENT"],
                      association_document_ids=[shared_id]))
        assert response.status_code == 200, response.text
        result = response.json()
        assert expected in result["content"]
        assert [citation["excerpt"] for citation in result["citations"]] == [expected]

    await asyncio.gather(*(ask(*entry) for entry in entries))
