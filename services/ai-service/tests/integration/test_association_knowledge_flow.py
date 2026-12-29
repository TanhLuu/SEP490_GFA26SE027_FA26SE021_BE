"""Main flow 5: the association manages its documents, members ask and start over."""
from uuid import uuid4

import pytest

pytestmark = [pytest.mark.integration, pytest.mark.mf05]


async def test_hidden_or_deleted_document_no_longer_answers(ai_host):
    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant)
    target = {"tenant_id": str(tenant), "source_type": "ASSOCIATION_DOCUMENT", "external_source_id": str(tenant),
              "external_document_id": document}

    async def show(active):
        response = await ai_host.client.post("/internal/ai/context/documents/activation", headers=ai_host.headers(tenant),
                                             json=target | {"source_version": "1", "is_active": active})
        assert response.status_code == 200, response.text

    async def sources():
        response = await ai_host.ask(tenant, [document])
        if response.status_code != 200:
            assert response.json()["code"] == "AI_CONTEXT_NOT_FOUND", response.text
            return []
        return [citation["external_document_id"] for citation in response.json()["citations"]]

    assert await sources() == [document]
    await show(False)
    assert await sources() == []
    await show(True)
    assert await sources() == [document]

    purge = await ai_host.client.post("/internal/ai/context/documents/purge", headers=ai_host.headers(tenant), json=target)
    assert purge.status_code == 200 and purge.json()["removed_versions"] == 1, purge.text
    assert await sources() == []


async def test_new_conversation_deletes_the_old_one_of_that_member_only(ai_host):
    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant)

    async def start(actor):
        response = await ai_host.client.post("/internal/ai/conversations", headers=ai_host.headers(tenant),
                                             json={"tenant_id": str(tenant), "external_actor_id": actor})
        assert response.status_code == 200, response.text
        return response.json()["conversation_id"]

    async def ask(actor, conversation):
        question = "Hội phí hằng năm là bao nhiêu?"
        return await ai_host.client.post("/internal/ai/assistant/answer", headers=ai_host.headers(tenant), json={
            "tenant_id": str(tenant), "conversation_id": conversation, "external_actor_id": actor, "user_message": question,
            "retrieval_query": question, "source_types": ["ASSOCIATION_DOCUMENT"], "association_document_ids": [document]})

    async def close(actor, conversation):
        response = await ai_host.client.post(f"/internal/ai/conversations/{conversation}/deactivate",
                                             headers=ai_host.headers(tenant), json={"tenant_id": str(tenant), "external_actor_id": actor})
        assert response.status_code == 200, response.text

    member, other = f"member-{uuid4()}", f"member-{uuid4()}"
    conversation = await start(member)
    assert (await ask(member, conversation)).status_code == 200
    assert (await ask(other, conversation)).json()["code"] == "AI_CONVERSATION_NOT_FOUND"

    await close(other, conversation)
    assert (await ask(member, conversation)).status_code == 200
    await close(member, conversation)
    assert (await ask(member, conversation)).json()["code"] == "AI_CONVERSATION_NOT_FOUND"
    assert (await ask(member, await start(member))).json()["history_message_count_used"] == 0
