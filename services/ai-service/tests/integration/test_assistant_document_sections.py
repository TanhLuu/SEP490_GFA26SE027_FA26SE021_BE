"""Section boundaries through the actual assistant API and Word/text upload."""
import json
from pathlib import Path

from docx import Document
import pytest

from tests.documents.files import docx_bytes
from tests.integration.file_pipeline import upload

pytestmark = pytest.mark.integration
MIME_DOCX = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
SUPPORT = "Ban Hội viên là đầu mối liên hệ cho câu hỏi về quy chế hội viên."
SUSPENSION = "Tạm ngừng tư cách hội viên và khóa tài khoản là hai việc riêng."
HOURS = "Ban Hội viên tiếp nhận đề nghị hỗ trợ vào buổi sáng các ngày làm việc."
FEE = "Hội phí thường niên của gói hội viên mẫu là 2000000 VND."
POLICY = (
    f"Chương III. Nghĩa vụ\nĐiều 6. Tạm ngừng\n{SUSPENSION}\n"
    f"Chương IV. Liên hệ\nĐiều 7. Hỗ trợ\n{SUPPORT}\nĐiều 8. Thời gian\n{HOURS}\n"
    f"Chương V. Tài chính\nĐiều 9. Hội phí\n{FEE}"
)
NO_EVIDENCE = "Chưa tìm thấy thông tin phù hợp trong tài liệu được phép đọc."


@pytest.mark.parametrize('citation_limit', [16, 2])
async def test_overview_reads_all_articles_and_labels_any_synthesis_limit(ai_host, citation_limit):
    facts = (
        'Doanh nghiệp nộp hồ sơ và xác nhận chấp hành quy chế hội viên.',
        'Mỗi doanh nghiệp được cử tối đa hai người tham dự chương trình.',
        'Gói hội viên kéo dài sáu tháng kể từ ngày hồ sơ được duyệt.',
        'Doanh nghiệp gửi đề nghị gia hạn trước khi gói hết hiệu lực.',
        'Hội viên được đăng nhu cầu giao thương trong phạm vi hiệp hội.',
        'Hiệp hội thông báo bằng văn bản khi tạm ngừng tư cách hội viên.',
        'Ban Hội viên tiếp nhận các đề nghị hỗ trợ qua văn phòng hiệp hội.',
    )
    intro = 'DỮ LIỆU MẪU BIZCONNECT — EVAL-01. Đây là tài liệu minh họa dùng trong buổi hướng dẫn.'
    detail = 'Văn phòng lưu biên bản trong hồ sơ của ban tổ chức.'
    policy = intro + '\n\n' + '\n\n'.join(f'Điều {number}. Quy định\n{fact} {detail}'
        for number, fact in enumerate(facts, 1))
    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant, policy, title='Quy chế hội viên')
    ai_host.settings.document_read_max_citations = citation_limit
    ai_host.models.answer_outputs = [{'sections': []}]
    question = 'Tóm tắt nội dung chính của tài liệu giúp tôi.'
    response = await ai_host.client.post('/internal/ai/assistant/answer', headers=ai_host.headers(tenant), json={
        'tenant_id': str(tenant), 'user_message': question, 'retrieval_query': question,
        'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': [document],
    })
    assert response.status_code == 200, response.text
    answer = response.json()
    coverage = answer['read_coverage']
    assert coverage['chunks_read'] == coverage['chunks_available'] == 8
    assert coverage['partial'] == (citation_limit == 2)
    assert detail not in answer['content']
    if citation_limit == 2:
        assert answer['content'].startswith('Đã đọc đủ các đoạn')
        assert len(answer['citations']) == 2
        assert facts[-1] in answer['content']
    else:
        assert 'Đây là tài liệu minh họa' in answer['content']
        assert all(fact in answer['content'] for fact in facts)
        assert len(answer['citations']) == 8
        assert sum(line.startswith('- ') for line in answer['content'].splitlines()) == 8
        assert answer['content'].count('**Tóm tắt “Quy chế hội viên”**') == 1
        assert '**Quy định**' not in answer['content']


async def test_summary_preserves_figures_and_conditions_with_the_fixed_complete_style(ai_host):
    tenant = await ai_host.tenant()
    fee = 'Phí tham dự là 350.000 đồng mỗi người.'
    cutoff = 'Nếu hủy từ ngày 20/12/2026 thì không được hoàn phí.'
    previous = 'Đợt trước đã có 18 doanh nghiệp tham gia.'
    detail = 'Văn phòng lưu biên bản trong hồ sơ của ban tổ chức.'
    document = await ai_host.document(tenant, f'Điều 1. Phí tham dự\n{fee} {cutoff} {previous} {detail}',
                                      title='Quy chế tham dự')
    question = 'Tóm tắt nội dung chính của tài liệu giúp tôi.'
    ai_host.models.answer_outputs = [{'sections': []}]
    response = await ai_host.client.post('/internal/ai/assistant/answer', headers=ai_host.headers(tenant), json={
        'tenant_id': str(tenant), 'user_message': question, 'retrieval_query': question,
        'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': [document],
    })
    assert response.status_code == 200, response.text
    answer = response.json()
    assert {citation['external_document_id'] for citation in answer['citations']} == {document}
    assert not answer['read_coverage']['partial']
    assert all(fact in answer['content'] for fact in (fee, cutoff, previous))
    assert any('Answer style: STANDARD' in message['content'] for call in ai_host.models.calls
               for message in call.get('messages', ()) if message['role'] == 'system')


async def test_current_event_question_names_the_program_from_the_selected_document(ai_host):
    tenant = await ai_host.tenant()
    example = 'Mỗi doanh nghiệp được cử tối đa hai người tham dự chương trình Hành trình xanh mẫu.'
    stored, document = await upload(ai_host, tenant, example.encode('utf-8'), 'program.txt', 'text/plain',
                                    title='Quy chế hội viên')
    assert stored.status_code == 200, stored.text
    hidden = await ai_host.document(tenant, 'Sự kiện Hội chợ Nội bộ đang mở đăng ký.')
    reply = await ask(ai_host, tenant, [document, hidden], 'Sự kiện đang có là gì?', selected=[document])
    assert reply.status_code == 200, reply.text
    answer = reply.json()

    assert 'Tài liệu nhắc đến chương trình “Hành trình xanh mẫu”.' in answer['content']
    assert 'Trạng thái đang mở cần đối chiếu' in answer['content']
    assert 'Hội chợ Nội bộ' not in answer['content']
    assert not answer['no_evidence']
    assert [(citation['external_document_id'], citation['excerpt']) for citation in answer['citations']] == [
        (document, example),
    ]


def available(sources, facts, key):
    return [{key: fact, 'source': source['source']}
            for fact in facts for source in sources if fact in source['quote']]


async def ask(host, tenant, documents, question, *, facts=(), operation='ANSWER',
              selected=None, conversation=None, rewrite=None, indices=()):
    host.models.query_outputs = [
        {'query': rewrite or question, 'subject': question, 'document_indices': list(indices)}]
    host.models.operation_outputs = [{'operation': operation}]
    host.models.answer_outputs = [lambda sources: {'sections': [
        {'text': item['text'], 'sources': [item['source']]}
        for item in available(sources, facts, 'text')
    ]}] * 2
    host.models.review_outputs = [lambda sources: {
        'verdict': 'EXTRACT' if available(sources, facts, 'quote') else 'NO_EVIDENCE',
        'passages': available(sources, facts, 'quote')[:2],
    }]
    request = {
        'tenant_id': str(tenant), 'user_message': question, 'retrieval_query': question,
        'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': documents,
        'no_evidence_message': NO_EVIDENCE,
    }
    if selected is not None:
        request['document_selection_ids'] = selected
    if conversation is not None:
        request.update(conversation_id=conversation, external_actor_id='section-test')
    return await host.client.post('/internal/ai/assistant/answer', headers=host.headers(tenant), json=request)


async def test_short_named_section_uses_only_its_verified_text(ai_host):
    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant, POLICY, title='Quy chế mẫu')
    ai_host.models.calls.clear()
    response = await ask(ai_host, tenant, [document], 'Nội dung phần hỗ trợ')
    assert response.status_code == 200
    answer = response.json()
    assert SUPPORT in answer['content'] and HOURS not in answer['content']
    assert [item['excerpt'] for item in answer['citations']] == [SUPPORT]
    assert not ai_host.models.calls


async def test_compact_summary_reuses_only_the_same_document_selection(ai_host, monkeypatch):
    tenant = await ai_host.tenant()
    a = await ai_host.document(tenant, POLICY, title='Quy chế mẫu')
    b = await ai_host.document(tenant, f'Điều 1. Hỗ trợ\n{HOURS}\nĐiều 2. Hội phí\n{FEE}', title='Quy chế khác')
    ai_host.models.calls.clear()
    from app.features.assistant import conversations
    from unittest.mock import AsyncMock
    read = AsyncMock(wraps=conversations.read_documents)
    monkeypatch.setattr(conversations, 'read_documents', read)

    async def start(question, selected):
        conversation = await ai_host.client.post('/internal/ai/conversations', headers=ai_host.headers(tenant),
            json={'tenant_id': str(tenant), 'external_actor_id': 'section-test'})
        return await ask(ai_host, tenant, [a, b], question, selected=[selected],
                         conversation=conversation.json()['conversation_id'])

    first = await start('Tóm tắt nội dung chính của tài liệu giúp tôi.', a)
    again = await start('Nội dung chính tài liệu', a)
    assert read.await_count == 1
    other = await start('Nội dung chính tài liệu', b)
    assert read.await_count == 2
    for result in (first, again, other):
        assert result.status_code == 200, result.text
    assert SUPPORT in first.json()['content'] == again.json()['content']
    assert first.json()['read_coverage'] == again.json()['read_coverage']
    assert again.json()['read_coverage']['documents_read'] == 1
    assert SUPPORT not in other.json()['content']
    assert {item['external_document_id'] for item in other.json()['citations']} == {b}
    assert not ai_host.models.calls


def answer_sources(host):
    return [
        source
        for call in host.models.calls if isinstance(call.get('messages'), list)
        for message in call['messages'] if message['role'] == 'user' and isinstance(message['content'], str)
        for source in message_sources(message['content'])
    ]


def message_sources(content):
    if not content.startswith('{'):
        return ()
    payload = json.loads(content)
    return payload.get('sources', ()) if isinstance(payload, dict) else ()


@pytest.mark.parametrize('question, operation', [
    ('Tóm tắt phần Hỗ trợ trong tài liệu này.', 'SUMMARIZE_DOCUMENT'),
    ('Cho tôi biết nội dung phần Hỗ trợ.', 'ANSWER'),
    ('Hỏi hỗ trợ thì liên hệ ai?', 'ANSWER'),
    ('Còn phần Hỗ trợ thì sao?', 'ANSWER'),
    ('Phan ho tro trong tai lieu neu gi?', 'ANSWER'),
    ('Điều 7', 'ANSWER'),
])
async def test_named_section_phrasings_exclude_adjacent_articles(ai_host, question, operation):
    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant, POLICY, title='Quy chế mẫu')
    response = await ask(ai_host, tenant, [document], question, facts=(SUPPORT, SUSPENSION, HOURS, FEE), operation=operation)
    assert response.status_code == 200, response.text
    answer = response.json()
    assert SUPPORT in answer['content']
    assert all(fact not in answer['content'] for fact in (SUSPENSION, HOURS, FEE))
    assert len(answer['citations']) == 1
    assert answer['read_coverage']['chunks_available'] == 1


@pytest.mark.parametrize('question', ['Điều 99 trong tài liệu nêu gì?', 'Điều 7 và Điều 99 nêu gì?'])
async def test_missing_article_does_not_use_nearby_articles(ai_host, question):
    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant, POLICY, title='Quy chế mẫu')
    response = await ask(ai_host, tenant, [document], question, facts=(SUPPORT, SUSPENSION, HOURS, FEE))
    assert response.status_code == 200, response.text
    assert response.json()['no_evidence'] is True
    assert response.json()['citations'] == []
    assert not answer_sources(ai_host)


async def test_two_numbered_articles_do_not_admit_a_third(ai_host):
    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant, POLICY, title='Quy chế mẫu')
    response = await ask(ai_host, tenant, [document], 'Điều 6 và 7 nêu gì?', facts=(SUSPENSION, SUPPORT, HOURS, FEE))
    assert response.status_code == 200, response.text
    content = response.json()['content']
    assert SUSPENSION in content and SUPPORT in content
    assert HOURS not in content and FEE not in content
    assert len(response.json()['citations']) == 2


async def test_dotted_article_number_does_not_match_its_parent_number(ai_host):
    tenant = await ai_host.tenant()
    document = await ai_host.document(
        tenant, f'Điều 7.1. Hỗ trợ\n{SUPPORT}\nĐiều 7.2. Thời gian\n{HOURS}', title='Quy chế mẫu',
    )
    missing = await ask(ai_host, tenant, [document], 'Điều 7 trong file nêu gì?', facts=(SUPPORT, HOURS))
    assert missing.status_code == 200 and missing.json()['no_evidence'], missing.text
    reply = await ask(ai_host, tenant, [document], 'Điều 7.1 trong file nêu gì?', facts=(SUPPORT, HOURS))
    assert reply.status_code == 200, reply.text
    assert SUPPORT in reply.json()['content'] and HOURS not in reply.json()['content']


async def test_article_lookup_with_all_documents_does_not_depend_on_top_k_headings(ai_host):
    tenant = await ai_host.tenant()
    policy = await ai_host.document(tenant, POLICY, title='Quy chế chính')
    other = [await ai_host.document(tenant, f'Điều 6. Tạm ngừng\n{SUSPENSION}', title=f'Phụ lục {i}')
             for i in range(1, 6)]
    reply = await ask(ai_host, tenant, [*other, policy], 'Điều 7 trong các tài liệu nêu gì?',
        facts=(SUPPORT, SUSPENSION), indices=[1])
    assert reply.status_code == 200, reply.text
    assert SUPPORT in reply.json()['content'] and SUSPENSION not in reply.json()['content']
    assert {item['external_document_id'] for item in reply.json()['citations']} == {policy}


async def test_duplicate_heading_asks_and_the_number_resolves_the_next_turn(ai_host):
    tenant = await ai_host.tenant()
    document = await ai_host.document(
        tenant, POLICY + f'\nChương VI. Bổ sung\nĐiều 10. Hỗ trợ\n{HOURS}', title='Quy chế mẫu',
    )
    conversation = await ai_host.client.post('/internal/ai/conversations', headers=ai_host.headers(tenant),
        json={'tenant_id': str(tenant), 'external_actor_id': 'section-test'})
    assert conversation.status_code == 200, conversation.text
    identity = conversation.json()['conversation_id']
    ambiguous = await ask(ai_host, tenant, [document], 'Phần Hỗ trợ nêu gì?', conversation=identity)
    assert ambiguous.status_code == 200, ambiguous.text
    assert 'Có nhiều mục phù hợp' in ambiguous.json()['content'] and not ambiguous.json()['citations']
    specific = await ask(ai_host, tenant, [document], 'Điều 7', facts=(SUPPORT, HOURS), conversation=identity)
    assert specific.status_code == 200, specific.text
    assert SUPPORT in specific.json()['content'] and HOURS not in specific.json()['content']


async def test_multi_document_scoping_keeps_selected_sections_separate(ai_host):
    tenant = await ai_host.tenant()
    other_support = 'Ban Thư ký phụ trách tiếp nhận các đề nghị hỗ trợ qua kênh trực tuyến.'
    hidden_support = 'Ban Đối ngoại tiếp nhận yêu cầu của các hội viên trong tài liệu nội bộ.'
    first = await ai_host.document(tenant, POLICY, title='Quy chế số Một')
    second = await ai_host.document(tenant,
        f'Điều 7. Hỗ trợ\n{other_support}\nĐiều 8. Hội phí\n{FEE}', title='Quy chế số Hai')
    hidden = await ai_host.document(tenant, f'Điều 7. Hỗ trợ\n{hidden_support}', title='Quy chế số Ba')
    reply = await ask(ai_host, tenant, [first, second, hidden], 'So sánh Điều 7 trong hai tài liệu',
        selected=[first, second], facts=(SUPPORT, other_support, FEE, hidden_support), operation='COMPARE', indices=[1])
    assert reply.status_code == 200, reply.text
    body = reply.json()
    assert SUPPORT in body['content'] and other_support in body['content']
    assert {item['external_document_id'] for item in body['citations']} == {first, second}
    assert all(text not in body['content'] for text in (SUSPENSION, FEE, hidden_support))
    assert hidden_support not in json.dumps(answer_sources(ai_host), ensure_ascii=False)
    singular = await ask(ai_host, tenant, [first, second], 'Phần Hỗ trợ trong tài liệu này nêu gì?',
        selected=[first, second], facts=(SUPPORT, other_support))
    assert singular.status_code == 200, singular.text
    assert 'Có nhiều mục phù hợp' in singular.json()['content'] and not singular.json()['citations']


async def test_current_document_selection_overrides_the_previous_topics_rewrite(ai_host):
    tenant = await ai_host.tenant()
    other_support = 'Văn phòng Hiệp hội tiếp nhận các câu hỏi hỗ trợ của doanh nghiệp.'
    first = await ai_host.document(tenant, POLICY, title='Quy chế số Một')
    second = await ai_host.document(tenant, f'Điều 7. Hỗ trợ\n{other_support}', title='Quy chế số Hai')
    conversation = await ai_host.client.post('/internal/ai/conversations', headers=ai_host.headers(tenant),
        json={'tenant_id': str(tenant), 'external_actor_id': 'section-test'})
    assert conversation.status_code == 200, conversation.text
    identity = conversation.json()['conversation_id']
    initial = await ask(ai_host, tenant, [first, second], 'Điều 6 nói gì?', selected=[first],
        conversation=identity, facts=(SUSPENSION, SUPPORT))
    assert initial.status_code == 200 and SUSPENSION in initial.json()['content']
    follow_up = await ask(ai_host, tenant, [first, second], 'Còn phần Hỗ trợ thì sao?', selected=[second],
        conversation=identity, rewrite='Điều 6. Tạm ngừng nói gì?', indices=[1], facts=(other_support, SUSPENSION))
    assert follow_up.status_code == 200, follow_up.text
    assert other_support in follow_up.json()['content'] and SUSPENSION not in follow_up.json()['content']
    assert {item['external_document_id'] for item in follow_up.json()['citations']} == {second}


@pytest.mark.parametrize('kind', ['txt', 'docx'])
async def test_uploaded_heading_limits_scope_in_text_and_native_word_headings(ai_host, kind):
    tenant = await ai_host.tenant()
    mime = 'text/plain'
    data = POLICY.encode('utf-8')
    if kind == 'docx':
        mime = MIME_DOCX
        word = Document()
        word.add_heading('Tạm ngừng', level=1)
        word.add_paragraph(SUSPENSION)
        word.add_heading('Hỗ trợ', level=1)
        word.add_paragraph(SUPPORT)
        word.add_heading('Thời gian', level=2)
        word.add_paragraph(HOURS)
        data = docx_bytes(word)
    uploaded, document = await upload(ai_host, tenant, data, 'policy.' + kind, mime, title='Quy chế thử nghiệm')
    assert uploaded.status_code == 200, uploaded.text
    response = await ask(ai_host, tenant, [document], 'Tóm tắt phần Hỗ trợ',
        facts=(SUPPORT, HOURS, SUSPENSION), operation='SUMMARIZE_SECTION')
    assert response.status_code == 200, response.text
    body = response.json()
    assert SUPPORT in body['content'] and SUSPENSION not in body['content']
    assert (HOURS in body['content']) == (kind == 'docx')
    assert all(item['external_document_id'] == document for item in body['citations'])


async def test_headingless_legacy_doc_does_not_answer_unmentioned_article(ai_host):
    tenant = await ai_host.tenant()
    fixture = Path(__file__).parents[1] / 'fixtures/documents/membership-policy.doc'
    uploaded, document = await upload(ai_host, tenant, fixture.read_bytes(), 'policy.doc', 'application/msword')
    assert uploaded.status_code == 200, uploaded.text
    response = await ask(ai_host, tenant, [document], 'Điều 99 nói gì?',
        facts=('Hội phí gia nhập lần đầu là 2.000.000 đồng cho một năm.',))
    assert response.status_code == 200, response.text
    assert response.json()['no_evidence'] is True
    assert not response.json()['citations']
    assert not answer_sources(ai_host)


async def test_concurrent_missing_turns_share_only_the_check_and_retry_later(ai_host, monkeypatch):
    import asyncio
    from app.core.errors import ErrorCode, ExecutionError
    from app.features.assistant import conversations

    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant, POLICY, title='Quy chế mẫu')
    question = 'Ai là người tài trợ cho chương trình học bổng?'
    entered, release = asyncio.Event(), asyncio.Event()
    calls = 0

    async def missing(*args, **kwargs):
        nonlocal calls
        calls += 1
        entered.set()
        await asyncio.wait_for(release.wait(), 8)
        raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)

    monkeypatch.setattr(conversations, 'read_documents', missing)
    async def start(actor):
        response = await ai_host.client.post('/internal/ai/conversations', headers=ai_host.headers(tenant),
            json={'tenant_id': str(tenant), 'external_actor_id': actor})
        return await ai_host.client.post('/internal/ai/assistant/answer', headers=ai_host.headers(tenant),
            json={'tenant_id': str(tenant), 'external_actor_id': actor, 'user_message': question,
                  'conversation_id': response.json()['conversation_id'], 'retrieval_query': question,
                  'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': [document],
                  'document_selection_ids': [document], 'no_evidence_message': NO_EVIDENCE})

    class Observed(dict):
        def get(self, key, default=None):
            if key in self:
                release.set()
            return super().get(key, default)

    # Observe the second arrival without using a wall-clock sleep.
    pending = Observed()
    monkeypatch.setattr(ai_host.database, 'pending_document_checks', pending)
    first = asyncio.create_task(start('first-reader'))
    await asyncio.wait_for(entered.wait(), 8)
    results = await asyncio.gather(first, start('second-reader'))
    assert calls == 1 and not pending
    assert all(r.status_code == 200 and r.json()['no_evidence'] and not r.json()['citations'] for r in results)
    assert (await start('later-reader')).json()['no_evidence']
    assert calls == 2


async def test_clarification_uses_only_locations_even_if_deadlines_share_the_same_label(ai_host):
    tenant = await ai_host.tenant()
    a = await ai_host.document(tenant, 'Địa điểm chiếu phim là Rạp Đồi. Hạn nộp chiếu phim là ngày 02/03/2028.',
                               title='Điện ảnh')
    b = await ai_host.document(tenant, 'Địa điểm biểu diễn là Nhà hát Lớn.', title='Âm nhạc')
    session = await ai_host.client.post('/internal/ai/conversations', headers=ai_host.headers(tenant),
        json={'tenant_id': str(tenant), 'external_actor_id': 'section-test'})
    key = session.json()['conversation_id']
    first = await ask(ai_host, tenant, [a, b], 'Địa điểm ở đâu?', conversation=key)
    options = first.json()['content']
    assert 'Địa điểm chiếu phim' in options and 'Địa điểm biểu diễn' in options and 'Hạn nộp' not in options
    reply = await ask(ai_host, tenant, [a, b], 'chiếu phim', conversation=key)
    answer = reply.json()
    assert 'Rạp Đồi' in answer['content'] and '2028' not in answer['content']
    assert {c['external_document_id'] for c in answer['citations']} == {str(a)}


async def test_absent_explicit_record_does_not_spend_a_model_call(ai_host):
    tenant = await ai_host.tenant()
    documents = [await ai_host.document(tenant, f'Đơn hàng CK{key} đã được bàn giao cho khách.',
                                        title=f'Sổ kho {key}') for key in range(500, 505)]
    ai_host.models.calls.clear()
    response = await ask(ai_host, tenant, documents, 'Trạng thái của đơn hàng CK880 là gì?', selected=documents)
    assert response.status_code == 200
    assert response.json()['no_evidence'] and not response.json()['citations']
    assert not ai_host.models.calls


async def test_semantic_search_embeds_once_across_selected_files(ai_host):
    from tests.integration.conftest import ANSWER, QUESTION
    tenant = await ai_host.tenant()
    documents = [await ai_host.document(tenant), await ai_host.document(tenant, ANSWER, title='Biểu phí')]
    await ai_host.document(tenant, 'Hội phí hằng năm là 77000000 VND.', title='Không được chọn')
    ai_host.models.calls.clear()
    response = await ask(ai_host, tenant, documents, QUESTION, selected=documents, facts=(ANSWER,))
    assert response.status_code == 200, response.text
    assert ANSWER in response.json()['content']
    assert len([call for call in ai_host.models.calls if 'input' in call]) == 1
    assert {c['external_document_id'] for c in response.json()['citations']} == set(documents)
    assert '77000000' not in str(ai_host.models.calls)


@pytest.mark.parametrize('has_sponsor', [True, False])
async def test_sponsorship_is_not_the_admission_price(ai_host, has_sponsor):
    tenant = await ai_host.tenant()
    fact = 'Quỹ Sao Mai cấp kinh phí cho trại hè.'
    price = 'Phí tham gia trại hè là 100.000 đồng mỗi người.'
    doc = await ai_host.document(tenant, price + (' ' + fact if has_sponsor else ''), title='Thông tin trại hè')
    ai_host.models.calls.clear()
    response = await ask(ai_host, tenant, [doc], 'Ai cấp kinh phí cho trại hè?', selected=[doc], facts=(fact,))
    assert response.status_code == 200
    answer = response.json()
    assert answer['no_evidence'] == (not has_sponsor)
    if has_sponsor:
        assert 'Sao Mai' in answer['content'] and answer['citations']
    else:
        # Only the general reader is asked; it finds no funder in the passage.
        assert not answer['citations'] and all(
            'input' in call or 'answer' in call['response_format']['json_schema']['schema']['properties']
            for call in ai_host.models.calls)
