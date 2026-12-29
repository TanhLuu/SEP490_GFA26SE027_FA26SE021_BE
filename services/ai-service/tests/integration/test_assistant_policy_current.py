import pytest

from app.features.assistant.intent_router import explicit_personal_lookup

pytestmark = [pytest.mark.integration, pytest.mark.mf05]


async def ask_policy(host, tenant, question, documents):
    response = await host.client.post('/internal/ai/assistant/answer', headers=host.headers(tenant), json={
        'tenant_id': str(tenant), 'user_message': question, 'retrieval_query': question,
        'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': documents,
    })
    assert response.status_code == 200, response.text
    return response.json()


async def test_independent_quantity_uses_only_verified_source_after_another_topic(ai_host):
    tenant = await ai_host.tenant()
    fact = 'Mỗi nhóm thực hành được sử dụng tối đa 3 kính hiển vi trong phòng thí nghiệm.'
    document = await ai_host.document(tenant, fact, title='Hướng dẫn thực hành')
    created = await ai_host.client.post('/internal/ai/conversations', headers=ai_host.headers(tenant), json={
        'tenant_id': str(tenant), 'external_actor_id': 'student'})
    payload = dict(tenant_id=str(tenant), external_actor_id='student', conversation_id=created.json()['conversation_id'],
                   source_types=['ASSOCIATION_DOCUMENT'], association_document_ids=[document],
                   no_evidence_message='Tài liệu chưa cung cấp thông tin để trả lời câu hỏi này.')

    async def ask(message):
        response = await ai_host.client.post('/internal/ai/assistant/answer', headers=ai_host.headers(tenant),
            json=dict(payload, user_message=message, retrieval_query=message))
        assert response.status_code == 200, response.text
        return response.json()

    ai_host.models.review_outputs = [{'verdict': 'NO_EVIDENCE', 'passages': []}]
    missing = await ask('Tên khoa học của cây bạch quả là gì?')
    assert missing['no_evidence'] and not missing['citations']
    ai_host.models.calls.clear()
    answer = await ask('Moi nhom thuc hanh duoc su dung toi da bao nhieu kinh hien vi')
    assert fact in answer['content']
    assert {row['external_document_id'] for row in answer['citations']} == {document}
    stages = [set(call['response_format']['json_schema']['schema']['properties'])
              for call in ai_host.models.calls if 'messages' in call]
    assert [stage for stage in stages if 'answer' not in stage] == [{'verdict', 'passages'}]


async def test_refund_cutoff_uses_policy_and_does_not_turn_into_a_transaction_lookup(ai_host):
    tenant = await ai_host.tenant()
    evidence = ('Chỉ hoàn phí nếu gửi yêu cầu hủy trước ngày 15/03/2027. '
                'Hủy từ ngày 15/03/2027 trở đi không được hoàn phí.')
    document = await ai_host.document(tenant, evidence, title='Chính sách hoàn phí')
    ai_host.models.query_outputs = ['invalid json', 'still invalid']

    answer = await ask_policy(ai_host, tenant, 'Hủy đúng ngày 15/03/2027 có được hoàn phí không?', [document])

    assert 'Hủy từ ngày 15/03/2027 trở đi không được hoàn phí.' in answer['content']
    assert {row['external_document_id'] for row in answer['citations']} == {document}
    assert all(row['excerpt'] in evidence for row in answer['citations'])
    live_question = 'Giao dịch của tôi đã được hoàn phí chưa?'
    assert explicit_personal_lookup(live_question)
    calls = len(ai_host.models.calls)
    status = await ask_policy(ai_host, tenant, live_question, [document])
    assert 'dữ liệu tài khoản thực tế' in status['content']
    assert status['citations'] == [] and len(ai_host.models.calls) == calls


async def test_named_role_resolves_to_the_current_version_and_original_statement(ai_host):
    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant,
        'Người phụ trách chương trình Summit là ông Đỗ Đức Anh.', title='Điều phối chương trình', source_version='1')
    current = 'Người phụ trách chương trình Summit là bà Lê Minh Anh.'
    await ai_host.document(tenant, f'{current}\nTrưởng ban tài chính là ông Trần Đức Anh.',
        external_id=document, title='Điều phối chương trình', source_version='2')
    ai_host.models.query_outputs = ['invalid json', 'still invalid']

    answer = await ask_policy(ai_host, tenant, 'Ai phụ trách chương trình Summit?', [document])

    assert current in answer['content']
    assert 'Đỗ Đức Anh' not in answer['content'] and 'Trần Đức Anh' not in answer['content']
    assert [(row['external_document_id'], row['source_version'], row['excerpt'])
            for row in answer['citations']] == [(document, '2', current)]


async def test_bilingual_fee_comparison_uses_two_bound_amounts_without_model_paraphrase(ai_host):
    tenant = await ai_host.tenant()
    source_vi = 'Hội phí thường niên năm 2027 là 2.400.000 đồng.'
    source_en = 'The annual membership fee for 2027 is 3,700,000 VND.'
    first = await ai_host.document(tenant, source_vi, title='Quy chế hội phí')
    second = await ai_host.document(tenant, source_en, title='Hướng dẫn hội phí')
    question = 'So sánh hội phí thường niên năm 2027 trong tất cả tài liệu đã chọn.'
    ai_host.models.operation_outputs = [{'operation': 'COMPARE'}]
    ai_host.models.query_outputs = [{'query': question, 'subject': 'hội phí thường niên', 'document_indices': []}]

    answer = await ask_policy(ai_host, tenant, question, [first, second])

    citations = {citation['external_document_id']: citation for citation in answer['citations']}
    assert set(citations) == {first, second}
    assert citations[first]['excerpt'] == source_vi
    assert citations[second]['excerpt'] == source_en
    assert '2.400.000' in citations[first]['supports'][0] and '3,700,000' not in citations[first]['supports'][0]
    assert '3,700,000' in citations[second]['supports'][0] and '2.400.000' not in citations[second]['supports'][0]
    assert not any('sections' in call.get('response_format', {}).get('json_schema', {})
                   .get('schema', {}).get('properties', {}) for call in ai_host.models.calls)
