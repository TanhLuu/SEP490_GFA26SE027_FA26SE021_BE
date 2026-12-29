"""Actual API/validation/isolated PostgreSQL; malformed model output is not user ambiguity."""
import json

import pytest
from sqlalchemy import func, select

from app.db.tenancy import tenant_scope
from app.models import AiConversationMessage, AiExecution
from tests.integration.conftest import ANSWER

pytestmark = [pytest.mark.integration, pytest.mark.mf05]
# A standalone question needs no planning call; one that points back ("đó") still does.
REFERRING='Hội phí hằng năm đó là bao nhiêu?'


async def test_invalid_operation_is_repaired_once_before_reading_authorized_documents(ai_host):
    tenant=await ai_host.tenant()
    document=await ai_host.document(tenant)
    ai_host.models.operation_outputs=['invalid json',{'operation':'ANSWER'}]
    response=await ai_host.ask(tenant,[document],question=REFERRING)
    assert response.status_code==200,response.text
    body=response.json()
    assert '2000000' in body['content'] and body['citations']
    calls=[call for call in ai_host.models.calls if 'operation' in call.get('response_format',{}).get('json_schema',{}).get('schema',{}).get('properties',{})]
    assert len(calls)==2
    assert {citation['external_document_id'] for citation in body['citations']}=={document}


async def test_exhausted_operation_repair_returns_technical_error_without_a_fake_clarification(ai_host):
    tenant=await ai_host.tenant()
    document=await ai_host.document(tenant)
    ai_host.models.operation_outputs=['invalid json','still invalid']
    response=await ai_host.ask(tenant,[document],question=REFERRING)
    assert response.status_code==502,response.text
    assert response.json()['code']=='AI_ASSISTANT_INVALID_RESPONSE'
    with tenant_scope(tenant):
        async with ai_host.database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiConversationMessage))==0
            assert await session.scalar(select(func.count()).select_from(AiExecution).where(
                AiExecution.prompt_version.like('documents-dialogue-clarify-%')))==0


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
        'text':'Gói du lịch trọn gói giá 2000000 VND.','sources':[1]}]}]
    response=await ai_host.ask(tenant,[document])
    assert response.status_code==200,response.text
    body=response.json()
    assert 'du lịch' not in body['content'] and ANSWER in body['content']
    assert body['citations'][0]['external_document_id']==document
    reviews=[call for call in ai_host.models.calls if 'verdict' in call.get(
        'response_format',{}).get('json_schema',{}).get('schema',{}).get('properties',{})]
    assert len(reviews)==1 and 'du lịch' not in json.dumps(reviews[0], ensure_ascii=False)


async def test_wrong_fee_cannot_reuse_another_amount_in_the_same_passage(ai_host):
    tenant=await ai_host.tenant()
    document=await ai_host.document(tenant,ANSWER+' Phí gia hạn là 1200000 VND.')
    ai_host.models.answer_outputs=[{'sections':[{
        'text':'Hội phí hằng năm là 1200000 VND.','sources':[1]}]}]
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


@pytest.mark.parametrize('question', ['Phần hỗ trợ trong tài liệu nêu gì', 'Điều 7 quy định gì?'])
async def test_named_support_section_does_not_quote_the_adjacent_suspension_clause(ai_host, question):
    tenant = await ai_host.tenant()
    support = (
        'Đầu mối xử lý câu hỏi quy chế là Ban Hội viên mẫu. Địa chỉ minh họa là hoivien@demo.invalid. '
        'Địa chỉ này chỉ phục vụ kiểm thử, không gửi thư thật.'
    )
    suspension = (
        'Tạm ngừng tư cách hội viên và khóa tài khoản là hai việc riêng. '
        'Tài liệu không xác nhận trạng thái thực tế của một doanh nghiệp cụ thể.'
    )
    document = await ai_host.document(tenant,
        f'Chương III. Quyền và nghĩa vụ\nĐiều 6. Tạm ngừng\n{suspension}\n\n'
        f'Chương IV. Liên hệ\nĐiều 7. Hỗ trợ\n{support}', title='D1')
    ai_host.models.query_outputs = [{'query': question, 'subject': 'hỗ trợ', 'document_indices': []}]
    ai_host.models.answer_outputs = ['not json', 'still not json']
    # A reviewer can select an authentic but off-topic quote when both articles are provided.
    ai_host.models.review_outputs = [lambda sources: {
        'verdict': 'EXTRACT',
        'passages': [
            {'source': source['source'], 'quote': quote}
            for quote in (support, suspension)
            for source in sources if quote in source['quote']
        ],
    }]
    response = await ai_host.client.post('/internal/ai/assistant/answer', headers=ai_host.headers(tenant), json={
        'tenant_id': str(tenant), 'user_message': question, 'retrieval_query': question,
        'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': [document],
    })
    assert response.status_code == 200, response.text
    body = response.json()
    assert support in body['content']
    assert 'Tạm ngừng tư cách hội viên' not in body['content']
    assert len(body['citations']) == 1
    assert not body['read_coverage']['partial']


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
