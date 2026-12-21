import pytest

pytestmark = pytest.mark.integration


async def test_bilingual_fee_comparison_uses_two_bound_amounts_without_model_paraphrase(ai_host):
    tenant = await ai_host.tenant()
    source_vi = 'Hội phí thường niên năm 2027 là 2.400.000 đồng.'
    source_en = 'The annual membership fee for 2027 is 3,700,000 VND.'
    first = await ai_host.document(tenant, source_vi, title='Quy chế hội phí')
    second = await ai_host.document(tenant, source_en, title='Hướng dẫn hội phí')
    question = 'So sánh hội phí thường niên năm 2027 trong tất cả tài liệu đã chọn.'
    ai_host.models.operation_outputs = [{'operation': 'COMPARE'}]
    ai_host.models.query_outputs = [{'query': question, 'subject': 'hội phí thường niên', 'document_indices': []}]

    answer = await ai_host.answer(tenant, [first, second], question=question)

    citations = {citation['external_document_id']: citation for citation in answer['citations']}
    assert set(citations) == {first, second}
    assert citations[first]['excerpt'] == source_vi
    assert citations[second]['excerpt'] == source_en
    assert '2.400.000' in citations[first]['supports'][0] and '3,700,000' not in citations[first]['supports'][0]
    assert '3,700,000' in citations[second]['supports'][0] and '2.400.000' not in citations[second]['supports'][0]
    assert not any('sections' in call.get('response_format', {}).get('json_schema', {})
                   .get('schema', {}).get('properties', {}) for call in ai_host.models.calls)
