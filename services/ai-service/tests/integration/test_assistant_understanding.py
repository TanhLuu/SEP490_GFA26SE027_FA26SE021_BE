"""Actual API/validation/isolated PostgreSQL; malformed model output is not user ambiguity."""
import json

import pytest
from sqlalchemy import func, select

from app.db.tenancy import tenant_scope
from app.models import AiConversationMessage

pytestmark=pytest.mark.integration


async def test_failed_rewrite_searches_the_original_question_without_widening_document_access(ai_host):
    tenant=await ai_host.tenant()
    foreign=await ai_host.tenant()
    document=await ai_host.document(tenant)
    hidden=await ai_host.document(tenant,'The annual membership fee is 99000000 VND.',title='Hidden policy')
    await ai_host.document(foreign,'The annual membership fee is 88000000 VND.',external_id=document)
    ai_host.models.calls.clear()
    ai_host.models.query_outputs=['invalid json','still invalid']
    body = await ai_host.answer(tenant,[document,hidden],[document])
    assert '2000000' in body['content']
    assert {citation['external_document_id'] for citation in body['citations']}=={document}
    assert '99000000' not in json.dumps(ai_host.models.calls)
    assert '88000000' not in json.dumps(ai_host.models.calls)


async def test_no_evidence_review_discards_even_a_well_formed_draft(ai_host):
    tenant=await ai_host.tenant()
    document=await ai_host.document(tenant)
    ai_host.models.review_outputs=[{'verdict':'NO_EVIDENCE','passages':[]}]
    response=await ai_host.ask(tenant,[document])
    # Without a configured no-evidence message, preserve the existing 404 contract.
    assert response.status_code==404,response.text
    assert response.json()['code']=='AI_CONTEXT_NOT_FOUND'
    with tenant_scope(tenant):
        async with ai_host.database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiConversationMessage))==0


async def test_invented_review_quotes_never_reach_a_persisted_answer(ai_host):
    tenant=await ai_host.tenant()
    document=await ai_host.document(tenant)
    ai_host.models.review_outputs=[{'verdict':'SUPPORTED','passages':[{
        'source':1,'quote':'A fabricated source quote that never existed.'}]}]*2
    response=await ai_host.ask(tenant,[document])
    assert response.status_code==502,response.text
    with tenant_scope(tenant):
        async with ai_host.database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiConversationMessage))==0
