import json
from types import SimpleNamespace

import pytest

from app.core.errors import ExecutionError
from app.features.assistant.document_evidence import DocumentAnswerValidator, EvidenceQuote
from app.features.assistant.multi_document_evidence import (
    complete_extractive_summary, literal_part_quote, part_question, summary_point,
)
from app.features.knowledge.temporal_evidence import complete_calendar_sentences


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
        (quote,), 200, 'Cần nộp giấy tờ gì? Khi nào tư cách hội viên có hiệu lực?', 'vi')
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
    validator = DocumentAnswerValidator(quotes, maximum, 'Tóm tắt nội dung tài liệu.', 'vi')

    assert complete_extractive_summary(quotes, validator) is None


def test_compact_summary_keeps_amounts_and_refund_cutoff():
    essential = ('Phí tham dự là 350.000 đồng mỗi người. '
                 'Nếu hủy từ ngày 20/12/2026 thì không được hoàn phí.')
    detail = 'Văn phòng lưu biên bản trong hồ sơ của ban tổ chức.'
    assert summary_point(f'{essential} {detail}') == essential


def test_calendar_completion_preserves_the_summary_list():
    answer = '- Nộp hồ sơ trước ngày 20/12/2026.\n- Hội phí là 350.000 đồng.'
    source = 'Nộp hồ sơ trước 17:00 ngày 20/12/2026.'
    assert complete_calendar_sentences(answer, source) == f'- {source}\n- Hội phí là 350.000 đồng.'
