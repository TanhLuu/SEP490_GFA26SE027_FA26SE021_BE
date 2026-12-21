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
    answer = await ai_host.answer(tenant, [document], question=question)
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
    context = {} if conversation is None else dict(conversation_id=conversation, external_actor_id='section-test')
    return await host.answer(tenant, documents, selected, question=question, no_evidence_message=NO_EVIDENCE, **context)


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


@pytest.mark.parametrize('question', ['Điều 99 trong tài liệu nêu gì?', 'Điều 7 và Điều 99 nêu gì?'])
async def test_missing_article_does_not_use_nearby_articles(ai_host, question):
    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant, POLICY, title='Quy chế mẫu')
    response = await ask(ai_host, tenant, [document], question, facts=(SUPPORT, SUSPENSION, HOURS, FEE))
    assert response['no_evidence'] is True
    assert response['citations'] == []
    assert not answer_sources(ai_host)


async def test_duplicate_heading_asks_and_the_number_resolves_the_next_turn(ai_host):
    tenant = await ai_host.tenant()
    document = await ai_host.document(
        tenant, POLICY + f'\nChương VI. Bổ sung\nĐiều 10. Hỗ trợ\n{HOURS}', title='Quy chế mẫu',
    )
    conversation = await ai_host.conversation(tenant, 'section-test')
    assert conversation.status_code == 200, conversation.text
    identity = conversation.json()['conversation_id']
    ambiguous = await ask(ai_host, tenant, [document], 'Phần Hỗ trợ nêu gì?', conversation=identity)
    assert 'Có nhiều mục phù hợp' in ambiguous['content'] and not ambiguous['citations']
    specific = await ask(ai_host, tenant, [document], 'Điều 7', facts=(SUPPORT, HOURS), conversation=identity)
    assert SUPPORT in specific['content'] and HOURS not in specific['content']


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
    body = reply
    assert SUPPORT in body['content'] and other_support in body['content']
    assert {item['external_document_id'] for item in body['citations']} == {first, second}
    assert all(text not in body['content'] for text in (SUSPENSION, FEE, hidden_support))
    assert hidden_support not in json.dumps(answer_sources(ai_host), ensure_ascii=False)
    singular = await ask(ai_host, tenant, [first, second], 'Phần Hỗ trợ trong tài liệu này nêu gì?',
        selected=[first, second], facts=(SUPPORT, other_support))
    assert 'Có nhiều mục phù hợp' in singular['content'] and not singular['citations']


async def test_current_document_selection_overrides_the_previous_topics_rewrite(ai_host):
    tenant = await ai_host.tenant()
    other_support = 'Văn phòng Hiệp hội tiếp nhận các câu hỏi hỗ trợ của doanh nghiệp.'
    first = await ai_host.document(tenant, POLICY, title='Quy chế số Một')
    second = await ai_host.document(tenant, f'Điều 7. Hỗ trợ\n{other_support}', title='Quy chế số Hai')
    conversation = await ai_host.conversation(tenant, 'section-test')
    assert conversation.status_code == 200, conversation.text
    identity = conversation.json()['conversation_id']
    initial = await ask(ai_host, tenant, [first, second], 'Điều 6 nói gì?', selected=[first],
        conversation=identity, facts=(SUSPENSION, SUPPORT))
    assert SUSPENSION in initial['content']
    follow_up = await ask(ai_host, tenant, [first, second], 'Còn phần Hỗ trợ thì sao?', selected=[second],
        conversation=identity, rewrite='Điều 6. Tạm ngừng nói gì?', indices=[1], facts=(other_support, SUSPENSION))
    assert other_support in follow_up['content'] and SUSPENSION not in follow_up['content']
    assert {item['external_document_id'] for item in follow_up['citations']} == {second}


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
    body = response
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
    assert response['no_evidence'] is True
    assert not response['citations']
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
        response = await ai_host.conversation(tenant, actor)
        return await ai_host.ask(
            tenant, [document],
            selected=[document],
            question=question,
            external_actor_id=actor,
            conversation_id=response.json()['conversation_id'],
            no_evidence_message=NO_EVIDENCE,
        )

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
