import json
from types import SimpleNamespace

import pytest

from app.core.errors import ExecutionError
from app.features.assistant.document_evidence import DocumentAnswerValidator, EvidenceQuote
from app.features.assistant.multi_document_evidence import literal_part_quote, part_question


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
