from uuid import UUID

import pytest

from app.db.tenancy import tenant_scope
from app.features.knowledge.service import ContextIngestionService

pytestmark = [pytest.mark.integration, pytest.mark.mf05]


async def test_follow_up_reuses_correct_document_and_switches_topics(ai_host):
    tenant = await ai_host.tenant()
    gold_fee = 'Hội phí hạng Vàng là 2000000 VND.'
    gold_deadline = 'Hạn đóng hội phí hạng Vàng là ngày 12/12/2026.'
    silver_fee = 'Hội phí hạng Bạc là 3000000 VND.'
    silver_deadline = 'Hạn đóng hội phí hạng Bạc là ngày 25/12/2026.'
    gold = await ai_host.document(tenant, f'{gold_fee}\n{gold_deadline}',
        external_id=UUID(int=1), title='Biểu phí dành cho hạng Vàng')
    silver = await ai_host.document(tenant, f'{silver_fee}\n{silver_deadline}',
        external_id=UUID(int=2), title='Biểu phí dành cho hạng Bạc')
    actor = 'follow-up-test'
    conversation = await ai_host.client.post('/internal/ai/conversations', headers=ai_host.headers(tenant),
        json={'tenant_id': str(tenant), 'external_actor_id': actor})
    assert conversation.status_code == 200, conversation.text

    async def ask(question, resolved, subject, indices, answer, *, invalid_rewrite=False, missing_review=False):
        ai_host.models.query_outputs = (['invalid json', 'still invalid'] if invalid_rewrite
            else [{'query': resolved, 'subject': subject, 'document_indices': indices}])
        ai_host.models.reader_outputs = [{'source': 1, 'answer': answer}]
        ai_host.models.answer_outputs = [{'sections': [{'text': answer, 'sources': [1]}]}]
        ai_host.models.review_outputs = ([{'verdict': 'NO_EVIDENCE', 'passages': []}] if missing_review
            else [{'verdict': 'SUPPORTED', 'passages': [{'source': 1, 'quote': answer}]}])
        response = await ai_host.client.post('/internal/ai/assistant/answer', headers=ai_host.headers(tenant), json={
            'tenant_id': str(tenant), 'conversation_id': conversation.json()['conversation_id'],
            'external_actor_id': actor, 'user_message': question, 'retrieval_query': question,
            'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': [gold, silver],
        })
        assert response.status_code == 200, response.text
        return response.json()

    first = await ask('Hội phí hạng Vàng là bao nhiêu?', 'Hội phí hạng Vàng là bao nhiêu?',
        'hạng Vàng', [1], gold_fee)
    assert [citation['external_document_id'] for citation in first['citations']] == [gold]
    follow_up = await ask('Vậy hạn đóng là khi nào?', 'Hạn đóng hội phí hạng Vàng là khi nào?',
        'hạng Vàng', [], gold_deadline)
    assert follow_up['history_message_count_used'] == 2
    assert '12/12/2026' in follow_up['content'] and '25/12/2026' not in follow_up['content']
    assert [citation['external_document_id'] for citation in follow_up['citations']] == [gold]

    switched = await ask('Còn hội phí hạng Bạc là bao nhiêu?', 'Hội phí hạng Bạc là bao nhiêu?',
        'hạng Bạc', [2], silver_fee)
    assert switched['history_message_count_used'] == 0
    assert [citation['external_document_id'] for citation in switched['citations']] == [silver]
    follow_up = await ask('Hạn thanh toán là ngày nào?', 'Hạn đóng hội phí hạng Bạc là ngày nào?',
        'hạng Bạc', [], silver_deadline, invalid_rewrite=True, missing_review=True)
    assert follow_up['history_message_count_used'] == 2
    assert '25/12/2026' in follow_up['content'] and '12/12/2026' not in follow_up['content']
    assert [citation['external_document_id'] for citation in follow_up['citations']] == [silver]
    assert all('route' not in call.get('response_format', {}).get('json_schema', {})
               .get('schema', {}).get('properties', {}) for call in ai_host.models.calls)

    with tenant_scope(tenant):
        await ContextIngestionService(ai_host.database, ai_host.settings).set_document_active(
            tenant, 'ASSOCIATION_DOCUMENT', str(tenant), silver, '1', False)
    before = len(ai_host.models.calls)
    unavailable = await ai_host.client.post('/internal/ai/assistant/answer', headers=ai_host.headers(tenant), json={
        'tenant_id': str(tenant), 'conversation_id': conversation.json()['conversation_id'],
        'external_actor_id': actor, 'user_message': 'Vậy hạn đóng là khi nào?',
        'retrieval_query': 'Vậy hạn đóng là khi nào?', 'source_types': ['ASSOCIATION_DOCUMENT'],
        'association_document_ids': [gold, silver],
    })
    assert unavailable.status_code == 200, unavailable.text
    assert 'không còn trong các nguồn được phép đọc' in unavailable.json()['content']
    assert unavailable.json()['citations'] == []
    assert len(ai_host.models.calls) == before
