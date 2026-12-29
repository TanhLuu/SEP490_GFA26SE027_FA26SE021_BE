"""Long-document evidence retrieval against isolated PostgreSQL, without real models."""
from unittest.mock import AsyncMock

import pytest
from sqlalchemy import select

from app.db.tenancy import tenant_scope
from app.models import AiContextChunk,AiContextDocument
from app.features.assistant.document_reading import collect_document_evidence
from app.features.execution.grounded_execution import create_grounded_execution_service
from app.features.knowledge.schemas import GroundedExecutionRequest
from tests.integration.test_assistant_long_live import long_text

pytestmark = [pytest.mark.integration, pytest.mark.mf05]


async def test_long_overview_reads_every_section_of_both_documents(ai_host):
    tenant = await ai_host.tenant()
    first = 'Hồ sơ gia nhập gồm đơn đăng ký và giấy chứng nhận đăng ký doanh nghiệp.'
    final = 'Chương trình kết nối kết thúc vào ngày 28/12/2026 tại hội trường chính.'
    subjects = ('đơn đăng ký', 'phiếu thu', 'thư mời', 'hợp đồng thuê', 'sổ quỹ', 'bảng chấm công', 'biển hiệu', 'máy chiếu', 'xe đưa đón', 'quà tặng')
    verbs = ('duyệt', 'lưu trữ', 'bàn giao', 'kiểm kê', 'tiêu hủy')
    duties = {number: f'Người phụ trách {subjects[number % 10]} phải {verbs[number // 10]} xong trước {number + 6} giờ của ngày làm việc kế tiếp.'
              for number in range(1, 50)}
    documents = [
        await ai_host.document(tenant, long_text(duties | {50: first}, sections=50), title='Quy chế hội viên', index=False),
        await ai_host.document(tenant, long_text({51: final}, sections=51), title='Quy chế sự kiện', index=False),
    ]
    question = 'Tóm tắt nội dung chính của tất cả tài liệu đã chọn.'
    response = await ai_host.client.post('/internal/ai/assistant/answer', headers=ai_host.headers(tenant), json={
        'tenant_id': str(tenant), 'user_message': question, 'retrieval_query': question,
        'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': documents,
        'document_selection_ids': documents,
    })
    assert response.status_code == 200, response.text
    result = response.json()
    read = '\n'.join(call['messages'][-1]['content'] for call in ai_host.models.calls if 'notes' in
                     call['response_format']['json_schema']['schema']['properties'])
    assert all(text in read for text in duties.values()) and first in read
    coverage = result['read_coverage']
    assert coverage['chunks_available'] == 101 and coverage['chunks_read'] == 100  # The back end takes no larger number.
    assert coverage['documents_read'] == coverage['documents_selected'] == 2
    assert not coverage['partial']
    # What 50 sections repeat word for word is said by none of the points.
    assert final in result['content'] and 'Bộ phận văn thư' not in result['content']
    assert result['content'].count('**Tóm tắt “') == 2
    assert {citation['external_document_id'] for citation in result['citations']} == set(documents)


async def test_focused_comparison_finds_late_facts_and_preserves_each_document(ai_host):
    tenant=await ai_host.tenant()
    a=await ai_host.document(tenant,long_text({77:'The annual membership fee for 2025 is 4000000 VND.'}),title='Policy 2025')
    b=await ai_host.document(tenant,long_text({79:'The annual membership fee for 2026 is 2000000 VND.'}),title='Policy 2026')
    hidden=await ai_host.document(tenant,long_text({77:'The annual membership fee is 99000000 VND.'}),title='Unselected policy')
    question='So sánh hội phí hằng năm trong các tài liệu năm 2025 và 2026.'
    ai_host.models.operation_outputs=[{'operation':'COMPARE'}]
    ai_host.models.query_outputs=[{'query':question,'subject':'hội phí hằng năm','document_indices':[]}]
    ai_host.models.translation_outputs = [
        {'query': 'Compare annual membership fees in 2025 and 2026 across all selected documents.'}
    ]
    ai_host.models.answer_outputs=[lambda sources: {'sections': [
        {'text': f'Hội phí hằng năm là {amount} VND.', 'sources': [source['source']]}
        for source in sources for amount in ('4000000', '2000000') if amount in source['quote']
    ]}]
    ai_host.models.calls.clear()
    response=await ai_host.client.post('/internal/ai/assistant/answer',headers=ai_host.headers(tenant),json={
        'tenant_id':str(tenant),'user_message':question,'retrieval_query':question,
        'source_types':['ASSOCIATION_DOCUMENT'],'association_document_ids':[a,b,hidden],'document_selection_ids':[a,b]})
    assert response.status_code==200,response.text
    body=response.json()
    assert '4000000' in body['content'] and '2000000' in body['content']
    assert {row['external_document_id'] for row in body['citations']}=={a,b}
    assert body['read_coverage']['chunks_read'] == body['read_coverage']['chunks_available'] == 160
    assert '99000000' not in str(ai_host.models.calls)


async def test_adjacent_exception_is_retrieved_with_the_same_active_tenant_filters(ai_host, monkeypatch):
    # Exercise retrieval and neighbour expansion independently of model-generated answers.
    monkeypatch.setattr('app.features.assistant.structured_reading.structured_quotes', AsyncMock(return_value=()))
    monkeypatch.setattr('app.features.assistant.document_reading.read_prose', AsyncMock(return_value=()))
    tenant=await ai_host.tenant()
    document=await ai_host.document(tenant,long_text({
        77:'Annual membership renewal requests qualify for the published refund policy.',
        78:'Exception: annual membership renewal fees are not refunded after the deadline.'}),title='Renewal policy')
    question='What is the annual membership renewal refund policy?'
    command=GroundedExecutionRequest(tenant_id=tenant,correlation_id='long-adjacent',capability='assistant.grounded',
        retrieval_query=question,source_types=('ASSOCIATION_DOCUMENT',),association_document_ids=(document,),
        messages=({'role':'user','content':question},))
    with tenant_scope(tenant):
        async with ai_host.database.sessions() as session:
            rows=(await session.execute(select(AiContextChunk,AiContextDocument).join(AiContextDocument).where(
                AiContextDocument.external_document_id==document,AiContextChunk.chunk_index==76))).all()
        chunk,stored=rows[0]
        from app.features.knowledge.schemas import ContextHit
        anchor=ContextHit(chunk.id,stored.id,stored.source_id,'ASSOCIATION_DOCUMENT',str(tenant),document,'1',
            stored.title,76,chunk.content,chunk.content_sha256,.5)
        grounded = create_grounded_execution_service(ai_host.database, ai_host.settings)
        grounded.retriever.retrieve = AsyncMock(return_value=(anchor,))
        evidence=await collect_document_evidence(grounded,command,[question],False,'ANSWER',question)
    hits=evidence.hits
    grounded.retriever.retrieve.assert_awaited()
    assert [hit.chunk_index for hit in hits[:2]] == [76, 77]
    assert any('Exception:' in hit.content and 'not refunded' in hit.content for hit in hits)
    assert {hit.external_document_id for hit in hits}=={document}
