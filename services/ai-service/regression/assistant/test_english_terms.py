import json
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import UUID

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.core.vietnamese_policy import is_vietnamese_prose
from app.features.assistant import answer_verification as review
from app.features.assistant import document_workflow as workflow
from app.features.assistant.assistant_query_translation import english_search_hint, search_terms
from app.features.assistant.document_evidence import DocumentAnswerValidator, EvidenceQuote
from app.features.assistant.english_terms import english_prose, reviewed_term


def proof(text, title='Manual'):
    return (EvidenceQuote(SimpleNamespace(content=text, title=title), text),)


@pytest.mark.parametrize('question,source,expected', [
    ('Ai ký biên bản?', 'The project manager signs the minutes.', 'người quản lý dự án'),
    ('Ai kiểm tra thiết bị?', 'Only the duty technician can inspect the equipment.', 'Chỉ kỹ thuật viên đang trực'),
    ('Ai ký biên bản?', 'Manual\nThe safety officer signs the minutes.', 'cán bộ an toàn'),
    ('Xử lý mất bao lâu?', 'Processing takes up to 12 business days.', 'tối đa 12 ngày làm việc'),
    ('Nhiệt độ là bao nhiêu?', 'The air must remain below 22 degrees Celsius.', 'dưới 22 độ C'),
    ('Khối lượng bao nhiêu?', 'The parcel weighs at least 20 kilograms.', 'ít nhất 20 kg'),
    ('Phòng thí nghiệm số mấy?', 'The laboratory number is 004.', 'số 004'),
    ('Mẫu gửi cho ai?', 'Samples are forwarded to the laboratory director.', 'giám đốc phòng thí nghiệm'),
    ('Dung dịch chứa chất gì?', 'The solution contains sodium chloride.', 'clorua natri'),
    ('Sơn chứa chất nào?', 'The paint contains zinc oxide.', 'oxit kẽm'),
])
def test_terms_compose_from_reviewed_words(question, source, expected):
    assert reviewed_term(question, proof(source)) == expected
    assert is_vietnamese_prose(expected)


@pytest.mark.parametrize('question,source', [
    ('Ai ký biên bản?', 'The project manager never signs the minutes.'),
    ('Ai ký biên bản?', 'The project manager signs the minutes if required.'),
    ('Ai ký biên bản?', 'The project manager signs the minutes on Fridays only.'),
    ('Ai ký biên bản?', 'The project manager and the clerk sign the minutes.'),
    ('Ai ký biên bản?', 'The project manager approves the minutes.'),
    ('Ai ký biên bản?', 'The station manager signs the minutes.'),
    ('Ai ký biên bản và khi nào?', 'The project manager signs the minutes.'),
    ('Tên người nhận mẫu là gì?', 'Samples are sent to the laboratory director.'),
    ('Ai gửi mẫu?', 'Samples are sent to the laboratory director.'),
    ('Dung dịch chứa chất gì?', 'The solution contains sodium chloride and water.'),
    ('Dung dịch chứa chất gì?', 'The solution contains no sodium chloride.'),
    ('Xử lý mất bao lâu?', 'Processing takes 3 to 5 working days.'),
    ('Xử lý mất bao lâu?', 'Processing takes 10 minutes if approved.'),
    ('Xử lý mất bao lâu?', 'Processing usually takes 10 minutes.'),
    ('Phòng thí nghiệm số mấy?', 'The laboratory number is 12 or 14.'),
    ('Ai ký biên bản?', 'Unless the manager is absent\nThe project manager signs the minutes.'),
])
def test_defer_to_full_review_for_ambiguous_or_qualified_terms(question, source):
    assert reviewed_term(question, proof(source)) is None


def test_no_clipped_clause_or_cross_document_splice():
    sentence = 'The project manager signs the minutes.'
    first = proof(sentence)
    assert reviewed_term('Ai ký biên bản?', first + proof('The technician signs the minutes.')) is None
    first[0].hit.content = 'It is not true that ' + sentence
    assert reviewed_term('Ai ký biên bản?', first) is None


async def test_english_hint_cannot_create_an_answer(monkeypatch):
    question = 'Phòng thí nghiệm nằm ở đâu?'
    quotes = proof('The laboratory is open to the public.')
    assert english_prose(quotes[0].quote)
    check = AsyncMock(return_value={'verdict': 'NO_EVIDENCE', 'passages': []})
    monkeypatch.setattr(review, 'review_evidence', check)
    monkeypatch.setattr(review, 'english_search_hint', AsyncMock(return_value='Where is the laboratory?'))
    with pytest.raises(ExecutionError) as error:
        await review.verify_answer(None, None, question, quotes, None, DocumentAnswerValidator(quotes, 500, question),
                                   8192, synthesize=AsyncMock(), audit=AsyncMock())
    assert error.value.code == ErrorCode.CONTEXT_NOT_FOUND
    assert check.await_count == 2
    assert check.await_args.args[3] == quotes


async def test_query_hint_requires_multiple_terms_from_source():
    terms = search_terms(['The north trail was closed in 2026.', 'contact@example.net'])
    assert terms == ['closed', 'north', 'trail']
    command = SimpleNamespace(tenant_id=UUID(int=1), correlation_id='hint')
    model = SimpleNamespace(execute=AsyncMock(return_value=SimpleNamespace(
        content='{"query":"Why was the Silk Road closed?"}')))
    assert await english_search_hint(model, command, 'Vì sao đường đóng?', vocabulary=terms) is None


async def test_retry_only_returns_original_passages(monkeypatch):
    text = 'The replacement motor is stored in the garage.'
    hit = SimpleNamespace(content=text)
    batch = [SimpleNamespace(hit=hit, text=s) for s in (
        text, text, 'The replacement motor is kept in the attic.')]
    hint = AsyncMock(return_value='Where is the replacement motor?')
    monkeypatch.setattr(workflow, 'english_search_hint', hint)
    _, matches = await workflow._recover_english_excerpt(None, None, 'Động cơ ở đâu?', [batch])
    assert matches == (EvidenceQuote(hit, text),)
    assert 'attic' not in hint.await_args.kwargs['vocabulary']


async def test_retry_keeps_exceptions_and_private_fields_out_of_hints():
    lines = ['The door is open to all visitors.\nExcept on public holidays.',
             'Contact the project team at staff@example.com.']
    batch = [SimpleNamespace(hit=SimpleNamespace(content=line), text=line) for line in lines]
    assert await workflow._recover_english_excerpt(None, None, 'Mở cửa lúc nào?', [batch]) == (None, ())


def test_causal_hint_uses_only_matching_event_and_keeps_reason_in_proof():
    text = ('The south bridge was closed because of flooding. '
            'The north bridge was closed because of repairs.')
    hit = SimpleNamespace(content=text)
    hint, (proof,) = workflow._causal_excerpt('Vì sao cầu phía bắc bị đóng?', {text: hit})
    assert 'north bridge' in hint and 'repairs' not in hint
    assert proof.quote == 'The north bridge was closed because of repairs.'
    assert workflow._causal_excerpt('Vì sao cầu bị đóng?', {text: hit}) is None
    assert workflow._causal_excerpt('Vì sao nhà ga phía bắc bị đóng?', {text: hit}) is None


@pytest.mark.parametrize('query', ['Why was the East bridge on Mars closed?',
                                   'Why was the bridge closed due to fire?'])
async def test_contextual_hint_rejects_unseen_place_or_suggested_cause(query):
    command = SimpleNamespace(tenant_id=UUID(int=1), correlation_id='evidence')
    model = SimpleNamespace(execute=AsyncMock(return_value=SimpleNamespace(
        content=json.dumps({'query': query}))))
    assert await english_search_hint(model, command, 'Vì sao cầu bị đóng?',
                                     vocabulary=['bridge', 'closed', 'east']) is None
