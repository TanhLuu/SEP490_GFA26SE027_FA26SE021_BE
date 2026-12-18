"""Grounding checks for multilingual claims and misleading questions."""
import json
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import UUID

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant import answer_verification
from app.features.assistant.answer_verification import proved_draft, reason_question, translation_scope, verified_translation
from app.features.assistant.claim_review import ClaimCheck, check_claims, reason_key, translate_cause
from app.features.assistant.document_evidence import DocumentAnswerValidator, EvidenceQuote
from app.features.assistant.document_synthesis import translation_messages


QUESTION = 'Thí nghiệm bị hủy vì lỗi kỹ thuật hay vì sao?'
SOURCE = 'The experiment was cancelled because of a power outage.'
COMMAND = SimpleNamespace(tenant_id=UUID(int=1), correlation_id='check-claims')


@pytest.mark.parametrize(('question', 'expected'), [
    ('Các học phần được nhắc đến trong tài liệu', [1]),
    ('Trong tài liệu có những học phần nào?', [1]),
    ('Những học phần nào được đề cập trong báo cáo?', [1]),
    ('Các học phần và học phí được nêu trong tài liệu', [1, 2]),
    ('So sánh các học phần và học phí', [1, 2]),
    ('Các môn được nhắc đến trong tài liệu', [1, 2]),
])
def test_focus_explicit_inventory_only(question, expected):
    quotes = [evidence('Học phần A và học phần B kéo dài 12 tuần.'), evidence('Học phí là 200.000 đồng.')]
    rows = [dict(source=i, quote=q.quote) for i, q in enumerate(quotes, 1)]
    selected = answer_verification.focused_mentions(question, rows, quotes)
    assert [row['source'] for row in selected] == expected
    assert json.dumps(answer_verification.extracted_sections(selected), ensure_ascii=False).count('Theo tài liệu') == 1


def test_focus_keeps_exceptions_and_section_context():
    question = 'Các gói được nhắc đến trong tài liệu'
    for second in ('Ngoại lệ dành cho doanh nghiệp mới.', 'Mức phí là 12 đồng.'):
        quotes = [evidence('Gói cơ bản được mở bán.'), evidence(second)]
        if second.startswith('Mức'):
            quotes[1].hit.content = '[Điều 2. Gói cơ bản]\n' + second
        rows = [dict(source=i, quote=q.quote) for i, q in enumerate(quotes, 1)]
        assert answer_verification.focused_mentions(question, rows, quotes) == rows


def evidence(text):
    return EvidenceQuote(SimpleNamespace(title='Private title', source_version=12), text)


def response(**data):
    return SimpleNamespace(content=json.dumps(data, ensure_ascii=False))


def test_cause_is_scoped_to_exact_evidence_and_not_a_suggested_explanation():
    original = evidence('Sample PP12 weighs 300 grams. ' + SOURCE + ' No replacement date has been set.')
    proof, cause = translation_scope(QUESTION, (original,))
    assert cause and proof == (EvidenceQuote(original.hit, SOURCE),)


@pytest.mark.parametrize('source', [
    'It may have been cancelled because of an outage.',
    'It was not cancelled because of the weather.',
    'Delivery was delayed due to snow. However the second shipment was delivered.',
    'The event was delayed because of rain and because of flooding.',
])
def test_uncertain_mixed_and_conditional_causes_cannot_use_shortcut(source):
    proof = (evidence(source),)
    assert translation_scope(QUESTION, proof) == (proof, False)


def test_unknown_cause_is_not_itself_a_cause():
    with pytest.raises(ExecutionError) as error:
        translation_scope(QUESTION, (evidence('The report does not specify a reason.'),))
    assert error.value.code == ErrorCode.CONTEXT_NOT_FOUND


def test_translation_does_not_include_file_metadata():
    _, messages = translation_messages((evidence(SOURCE),), QUESTION)
    assert json.loads(messages[-1].content)['sources'] == [{'source': 1, 'quote': SOURCE}]


@pytest.mark.parametrize('other', ['Do lỗi kỹ thuật gây mất điện.', 'Do không mất điện.', 'Do mất diện.'])
def test_changed_reason_is_not_a_formatting_difference(other):
    assert reason_key('Vì mất điện') == reason_key('Do mất điện.')
    assert reason_key('Vì mất điện') != reason_key(other)


async def test_disagreement_does_not_publish_either_translation():
    execution = SimpleNamespace(execute=AsyncMock(side_effect=[
        response(translation='Do mất điện.'), response(translation='Do lỗi kỹ thuật gây mất điện.')]))
    validator = DocumentAnswerValidator((evidence(SOURCE),), 500, QUESTION)
    with pytest.raises(ExecutionError) as error:
        await translate_cause(execution, COMMAND, validator, 8192)
    assert error.value.code == ErrorCode.CONTEXT_NOT_FOUND
    for call in execution.execute.await_args_list:
        assert call.args[0].messages[-1].content == 'Dịch: because of a power outage.'


async def test_unsupported_detail_overrules_positive_verdict_and_sources_are_isolated():
    execution = SimpleNamespace(execute=AsyncMock(return_value=response(
        support='YES', meaning='a technical error', unsupported_detail='technical error')))
    answer = response(sections=[dict(text='Do lỗi kỹ thuật.', sources=[2])])
    with pytest.raises(ExecutionError) as error:
        await check_claims(execution, COMMAND, answer.content,
                           (evidence('Technical error.'), evidence(SOURCE)), 8192)
    assert error.value.code == ErrorCode.ASSISTANT_INVALID_RESPONSE
    pairs = json.loads(execution.execute.await_args.args[0].messages[-1].content)
    assert pairs == [{'claim': 'Do lỗi kỹ thuật.', 'evidence': [SOURCE]}]


async def test_rejected_translation_never_reaches_user():
    answer = response(sections=[dict(text='Do lỗi kỹ thuật.', sources=[1])])
    audit = AsyncMock(side_effect=ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE))
    with pytest.raises(ExecutionError) as error:
        await verified_translation(DocumentAnswerValidator((evidence(SOURCE),), 500, QUESTION),
                                   AsyncMock(return_value=answer), audit)
    assert error.value.code == ErrorCode.CONTEXT_NOT_FOUND


def test_incomplete_verdict_cannot_be_treated_as_evidence():
    with pytest.raises(ExecutionError):
        ClaimCheck().validate('{"support":"YES"}')


def test_narrow_proof_replaces_original_chunk_and_renumbers_citations():
    sentence = 'Thư viện đóng cửa do mất điện.'
    chunk = evidence('Lịch nghỉ hè. ' + sentence + ' Sân vận động đóng cửa do mưa.')
    validator = DocumentAnswerValidator((evidence('Chương mở đầu.'), chunk), 500, 'Thư viện đóng cửa vì sao?')
    draft = response(sections=[dict(text=sentence, sources=[2])]).content
    checked, proof = proved_draft(draft, [{'source': 2, 'quote': sentence}], validator)
    assert proof == (EvidenceQuote(chunk.hit, sentence),)
    assert json.loads(checked)['sections'] == [dict(text=sentence, sources=[1])]


async def test_provider_unavailability_is_not_reported_as_missing_evidence():
    failed = AsyncMock(side_effect=ExecutionError(ErrorCode.TIMEOUT))
    with pytest.raises(ExecutionError) as error:
        await verified_translation(DocumentAnswerValidator((evidence(SOURCE),), 500, QUESTION),
                                   failed, AsyncMock())
    assert error.value.code == ErrorCode.TIMEOUT


@pytest.mark.parametrize(('question', 'expected'), [
    ('Vì sao chuyến bay bị hủy, có phải do mưa không?', 'Vì sao chuyến bay bị hủy?'),
    ('Chuyến bay bị hủy do mưa đúng không, lý do là gì?', 'Vì sao Chuyến bay bị hủy?'),
    ('Tại sao phải nộp hồ sơ và khi nào có kết quả?', 'Tại sao phải nộp hồ sơ và khi nào có kết quả?'),
])
def test_reason_question_keeps_the_subject_and_drops_only_speculation(question, expected):
    assert reason_question(question) == expected


async def test_non_vietnamese_translation_gets_one_fresh_pair_without_metadata():
    execution = SimpleNamespace(execute=AsyncMock(side_effect=[
        response(translation='The power went out.'),
        response(translation='Do mất điện.'), response(translation='Vì mất điện.')]))
    validator = DocumentAnswerValidator((evidence(SOURCE),), 500, QUESTION)
    answer = await translate_cause(execution, COMMAND, validator, 8192)
    assert json.loads(answer)['sections'] == [dict(text='Do mất điện.', sources=[1])]
    assert execution.execute.await_count == 3
    assert execution.execute.await_args.args[0].messages[-1].content == 'because of a power outage.'


async def test_cross_language_retry_still_requires_verbatim_proof(monkeypatch):
    question = 'Vì sao chuyến phà bị chậm?'
    quote = evidence('The ferry was delayed because of fog.')
    quote.hit.content = quote.quote
    validator = DocumentAnswerValidator((quote,), 500, question)
    review = AsyncMock(return_value={'verdict': 'NO_EVIDENCE', 'passages': []})
    monkeypatch.setattr(answer_verification, 'review_evidence', review)
    monkeypatch.setattr(answer_verification, 'english_search_hint', AsyncMock(return_value='Why is the ferry delay?'))
    monkeypatch.setattr(answer_verification, 'ranked_paragraphs', lambda *_: ())
    with pytest.raises(ExecutionError) as error:
        await answer_verification.verify_answer(None, COMMAND, question, (quote,), None, validator, 8192,
                                                synthesize=AsyncMock(), audit=AsyncMock())
    assert error.value.code == ErrorCode.CONTEXT_NOT_FOUND
    assert review.await_count == 2
    assert review.await_args.args[3] == (quote,)
    assert review.await_args.kwargs['resolved_question'] == 'Why is the ferry delay?'
