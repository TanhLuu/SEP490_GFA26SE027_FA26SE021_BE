"""Actual API/validation/isolated PostgreSQL; malformed model output is not user ambiguity."""
import json

import pytest
from sqlalchemy import func, select

from app.db.tenancy import tenant_scope
from app.models import AiConversationMessage, AiExecution
from tests.integration.conftest import ANSWER

pytestmark=pytest.mark.integration


async def test_invalid_routing_is_repaired_once_before_reading_authorized_documents(ai_host):
    tenant=await ai_host.tenant()
    document=await ai_host.document(tenant)
    ai_host.models.routing_outputs=['invalid json',{'route':'DOCUMENTS'}]
    response=await ai_host.ask(tenant,[document])
    assert response.status_code==200,response.text
    body=response.json()
    assert '2000000' in body['content'] and body['citations']
    calls=[call for call in ai_host.models.calls if 'route' in call.get('response_format',{}).get('json_schema',{}).get('schema',{}).get('properties',{})]
    assert len(calls)==2
    assert {citation['external_document_id'] for citation in body['citations']}=={document}


async def test_exhausted_routing_repair_returns_technical_error_without_a_fake_clarification(ai_host):
    tenant=await ai_host.tenant()
    document=await ai_host.document(tenant)
    ai_host.models.routing_outputs=['invalid json','still invalid']
    response=await ai_host.ask(tenant,[document])
    assert response.status_code==502,response.text
    assert response.json()['code']=='AI_ASSISTANT_INVALID_RESPONSE'
    with tenant_scope(tenant):
        async with ai_host.database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiConversationMessage))==0
            assert await session.scalar(select(func.count()).select_from(AiExecution).where(
                AiExecution.prompt_version=='documents-dialogue-clarify-v1'))==0


async def test_failed_rewrite_searches_the_original_question_without_widening_document_access(ai_host):
    tenant=await ai_host.tenant()
    foreign=await ai_host.tenant()
    document=await ai_host.document(tenant)
    hidden=await ai_host.document(tenant,'The annual membership fee is 99000000 VND.',title='Hidden policy')
    await ai_host.document(foreign,'The annual membership fee is 88000000 VND.',external_id=document)
    ai_host.models.calls.clear()
    ai_host.models.query_outputs=['invalid json','still invalid']
    response=await ai_host.ask(tenant,[document,hidden],[document])
    assert response.status_code==200,response.text
    body=response.json()
    assert '2000000' in body['content']
    assert {citation['external_document_id'] for citation in body['citations']}=={document}
    assert '99000000' not in json.dumps(ai_host.models.calls)
    assert '88000000' not in json.dumps(ai_host.models.calls)


async def test_wrong_entity_is_replaced_with_original_evidence_before_publication(ai_host):
    tenant=await ai_host.tenant()
    document=await ai_host.document(tenant)
    ai_host.models.answer_outputs=[{'sections':[{
        'text':'The exclusive tropical travel package costs 2000000 VND.','sources':[1]}]}]
    response=await ai_host.ask(tenant,[document])
    assert response.status_code==200,response.text
    body=response.json()
    assert 'travel' not in body['content'] and ANSWER in body['content']
    assert body['citations'][0]['external_document_id']==document
    reviews=[call for call in ai_host.models.calls if 'verdict' in call.get(
        'response_format',{}).get('json_schema',{}).get('schema',{}).get('properties',{})]
    assert len(reviews)==1 and 'travel' not in json.dumps(reviews[0])


async def test_wrong_fee_cannot_reuse_another_amount_in_the_same_passage(ai_host):
    tenant=await ai_host.tenant()
    document=await ai_host.document(tenant,ANSWER+' Renewal costs 1200000 VND.')
    ai_host.models.answer_outputs=[{'sections':[{
        'text':'The annual membership fee is 1200000 VND.','sources':[1]}]}]
    response=await ai_host.ask(tenant,[document])
    assert response.status_code==200,response.text
    body=response.json()
    assert '2000000' in body['content'] and '1200000' not in body['content']
    assert body['citations'] and not body['no_evidence']


async def test_exhausted_synthesis_repair_can_publish_a_verified_source_extract(ai_host):
    tenant=await ai_host.tenant()
    document=await ai_host.document(tenant)
    ai_host.models.answer_outputs=['not json','still not json']
    response=await ai_host.ask(tenant,[document])
    assert response.status_code==200,response.text
    assert ANSWER in response.json()['content'] and response.json()['citations']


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
