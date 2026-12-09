import pytest

from tests.integration import conftest

pytestmark = pytest.mark.integration


@pytest.mark.parametrize('source', [
    'Members must submit the Microsoft business registration certificate.',
    'Hội viên phải nộp giấy chứng nhận đăng ký doanh nghiệp của Microsoft.',
])
async def test_vietnamese_answer_uses_original_citations_and_preserves_names(ai_host, monkeypatch, source):
    question = 'Hồ sơ gia nhập theo tài liệu của Microsoft gồm giấy tờ gì?'
    answer = 'Hội viên phải nộp giấy chứng nhận đăng ký doanh nghiệp của Microsoft.'
    monkeypatch.setattr(conftest, 'QUESTION', question)
    monkeypatch.setattr(conftest, 'ANSWER', answer)
    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant, text=source, title='Microsoft Membership Policy')
    ai_host.models.query_outputs = [{'query': question, 'subject': 'hồ sơ gia nhập', 'document_indices': []}]

    response = await ai_host.ask(tenant, [document])

    assert response.status_code == 200, response.text
    payload = response.json()
    assert payload['content'] == answer
    assert [item['external_document_id'] for item in payload['citations']] == [document]
    assert source in payload['citations'][0]['excerpt']


@pytest.mark.parametrize(('question', 'expected'), [
    ('Xin chào!', 'Xin chào'),
    ('Bạn là ai?', 'Tôi là trợ lý tài liệu'),
])
async def test_server_owned_vietnamese_reply_can_be_persisted(ai_host, monkeypatch, question, expected):
    monkeypatch.setattr(conftest, 'QUESTION', question)
    tenant = await ai_host.tenant()
    if question == 'Bạn là ai?':
        ai_host.models.routing_outputs = [{'route': 'SOCIAL'}]
        ai_host.models.operation_outputs = [{'operation': 'IDENTITY'}]

    response = await ai_host.ask(tenant, [])

    assert response.status_code == 200, response.text
    assert response.json()['content'].startswith(expected)
