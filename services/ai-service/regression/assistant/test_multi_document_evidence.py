import json
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.document_evidence import DocumentAnswerValidator, EvidenceQuote
from app.features.assistant.multi_document_evidence import (
    complete_extractive_summary, literal_part_quote, part_question, review_documents, summary_point,
)
from app.features.knowledge.temporal_evidence import complete_calendar_sentences
from app.features.execution.schemas import ExecutionRequest, Message


@pytest.mark.parametrize('failure', [None, ErrorCode.ASSISTANT_INVALID_RESPONSE, ErrorCode.OUTPUT_TRUNCATED])
async def test_review_keeps_an_exact_answer_when_its_two_passage_batch_is_skipped(failure):
    document = uuid4()
    text = 'Hội phí gia nhập lần đầu là 2.000.000 đồng cho một năm.'
    noise = 'Văn phòng lưu biên bản và kiểm tra danh mục định kỳ.'
    quotes = tuple(EvidenceQuote(SimpleNamespace(document_id=document, chunk_id=uuid4(), content=value), value)
                   for value in (text, noise))
    execution = SimpleNamespace(execute=AsyncMock(
        return_value=SimpleNamespace(content='{"passages": []}'),
        side_effect=ExecutionError(failure) if failure else None))
    request = ExecutionRequest(tenant_id=uuid4(), capability='assistant.understanding', correlation_id='review',
        messages=(Message(role='user', content='Hội phí gia nhập bao nhiêu?'),))

    result = await review_documents(execution, request,
        'Hồ sơ gia nhập cần giấy tờ gì, hội phí gia nhập bao nhiêu và khi nào có hiệu lực?',
        quotes, 8192, None)

    assert tuple(q.quote for q in result.quotes) == (text,)
    assert result.partial is (failure is not None)
    assert result.calls == 1 and execution.execute.await_count == 1


@pytest.mark.parametrize(('question', 'expected'), [
    ('Từ tất cả tài liệu đã chọn, phí bao nhiêu?', 'phí bao nhiêu?'),
    ('Hội phí gia nhập được ghi thế nào trong tất cả tài liệu đã chọn?', 'Hội phí gia nhập được ghi thế nào?'),
    ('Tất cả giấy tờ cần nộp là gì?', 'Tất cả giấy tờ cần nộp là gì?'),
])
def test_per_source_review_keeps_the_requested_fact(question, expected):
    assert part_question(question) == expected


def test_common_membership_terms_do_not_establish_relevance():
    text = 'Tư cách hội viên chỉ có hiệu lực sau khi hồ sơ được duyệt.'
    quote = EvidenceQuote(SimpleNamespace(content=text), text)

    assert literal_part_quote((quote,), 'Trợ cấp điện thoại cho hội viên là bao nhiêu?') is None


def test_document_reader_rejects_a_draft_that_only_repeats_the_question():
    section = 'Cần nộp giấy tờ gì?'
    quote = EvidenceQuote(SimpleNamespace(), 'Hồ sơ gia nhập phải có đơn đăng ký.')
    validator = DocumentAnswerValidator(
        (quote,), 200, 'Cần nộp giấy tờ gì? Khi nào tư cách hội viên có hiệu lực?')
    draft = json.dumps({'sections': [{'text': section, 'sources': [1]}]})

    with pytest.raises(ExecutionError):
        validator.validate(draft)


@pytest.mark.parametrize(('maximum', 'second'), [
    (120, 'Doanh nghiệp nộp đơn gia hạn trước ngày kết thúc kỳ hiện tại.'),
    (400, 'Annual membership dues are payable by bank transfer.'),
])
def test_complete_extract_requires_room_and_vietnamese_prose(maximum, second):
    hit = SimpleNamespace(document_id=1, title='Quy chế hội viên')
    quotes = (
        EvidenceQuote(hit, 'Hội phí thường niên là 2.000.000 đồng.'),
        EvidenceQuote(hit, second),
    )
    validator = DocumentAnswerValidator(quotes, maximum, 'Tóm tắt nội dung tài liệu.')

    assert complete_extractive_summary(quotes, validator) is None


def test_compact_summary_keeps_amounts_and_refund_cutoff():
    essential = ('Phí tham dự là 350.000 đồng mỗi người. '
                 'Nếu hủy từ ngày 20/12/2026 thì không được hoàn phí.')
    detail = 'Văn phòng lưu biên bản trong hồ sơ của ban tổ chức.'
    assert summary_point(f'{essential} {detail}') == essential


def test_summary_retains_qualifications_and_uses_only_plain_section_labels():
    hit = SimpleNamespace(document_id=1, title='Hướng dẫn học tập',
                          content='[Hướng dẫn học tập › Bài 2. Điều kiện dự thi]\nNội dung')
    other = SimpleNamespace(document_id=1, title=hit.title,
                            content='[Hướng dẫn học tập › [Xem](https://example.org)]\nNội dung')
    rule = 'Sinh viên nộp bài cuối kỳ. Nộp bài không đồng nghĩa với việc được dự thi.'
    quotes = (EvidenceQuote(hit, rule), EvidenceQuote(other, 'Sinh viên phải mang thẻ dự thi.'))
    result = complete_extractive_summary(quotes, DocumentAnswerValidator(quotes, 600, 'Tóm tắt.'))
    section, = json.loads(result)['sections']
    assert rule in section['text'] and '**Điều kiện dự thi**' in section['text']
    assert 'example.org' not in section['text']
    assert section['sources'] == [1, 2]


def test_summary_keeps_simulation_scope_without_reference_number():
    hit = SimpleNamespace(document_id=1, title='Quy trình thử nghiệm')
    quotes = (EvidenceQuote(hit, 'Dữ liệu mô phỏng — REF-123. Không phải kết quả thực tế của thí nghiệm.'),)
    result = complete_extractive_summary(quotes, DocumentAnswerValidator(quotes, 300, 'Tóm tắt.'))
    assert 'Dữ liệu mô phỏng. Không phải kết quả thực tế' in result
    assert 'REF-123' not in result


def test_summary_moves_simulation_notice_with_its_source_index():
    hit = SimpleNamespace(document_id=1, title='Hướng dẫn')
    notice = EvidenceQuote(hit, 'Dữ liệu mô phỏng. Không phải kết quả thực tế.')
    facts = tuple(EvidenceQuote(hit, f'Bài tập số {n} dành cho sinh viên.') for n in range(1, 5))
    quotes = (notice, *facts)
    result = complete_extractive_summary(quotes, DocumentAnswerValidator(quotes, 900, 'Tóm tắt.'))
    first, last = json.loads(result)['sections']
    assert first['sources'] == [2, 3, 4, 5]
    assert last['sources'] == [1] and notice.quote in last['text']


def test_calendar_completion_preserves_the_summary_list():
    answer = '- Nộp hồ sơ trước ngày 20/12/2026.\n- Hội phí là 350.000 đồng.'
    source = 'Nộp hồ sơ trước 17:00 ngày 20/12/2026.'
    assert complete_calendar_sentences(answer, source) == f'- {source}\n- Hội phí là 350.000 đồng.'
