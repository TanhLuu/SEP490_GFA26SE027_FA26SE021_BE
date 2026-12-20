"""Regression checks for source-preserving English record translation."""
import pytest

from app.features.assistant.english_records import render_record


@pytest.mark.parametrize(('source', 'expected'), [
    ('Submit the application to Mina Chen by 29/02/2028.',
     'Nộp đơn cho Mina Chen chậm nhất ngày 29/02/2028.'),
    ('Deliver the monthly invoice to Henry Lee by 31/10/2030 with reference AB-507.',
     'Giao hóa đơn tháng cho Henry Lee chậm nhất ngày 31/10/2030 với mã tham chiếu AB-507.'),
    ('Registration closes at 23:59 on 26/10/2030.',
     'Đóng đăng ký lúc 23:59 ngày 26/10/2030.'),
    ('The supervisor must be notified within 2 hours if a disruption occurs.',
     'Khi có gián đoạn, phải thông báo cho người giám sát trong vòng 2 giờ.'),
    ('Minimum number of samples per batch — 2025: 10 samples; 2030: 21 samples',
     'Số mẫu tối thiểu mỗi đợt — 2025: 10 mẫu; 2030: 21 mẫu.'),
])
def test_render_explicit_fields(source, expected):
    assert render_record(source) == expected


@pytest.mark.parametrize('text', [
    'Do not submit the application to Mina Chen by 29/02/2028.',
    'Submit the application to Mina Chen by 29/02/2027.',
    'Submit the application to Mina Chen before 20/05/2028.',
    'Submit the application to Mina Chen by 20/05/2028 unless waived.',
    'Registration closes at 24:59 on 26/10/2030.',
    'The supervisor must not be notified within 2 hours if a disruption occurs.',
    'Minimum number of samples per batch — 2025: 10 samples; 2025: 21 samples',
    'Maximum number of sheets per file — 2025: 12 sheets; 2026: 31 pages',
    'Maximum number of charts per box — 2025: 10 charts; 2030: 21 charts',
    'The science team is led by Henry Ford. The laboratory is located at Red River.',
])
def test_ambiguous_or_qualified_record_requires_full_translation(text):
    assert render_record(text) is None


def test_do_not_substitute_activity_for_named_location():
    text = 'The science team is led by Henry Ford. The laboratory is located at Red River.'
    assert render_record(text, 'Science Team') == 'Người phụ trách Science Team là Henry Ford. Phòng thí nghiệm đặt tại Red River.'
    assert render_record(text, 'Another Team') is None


def test_reconstructed_record_must_match_source_and_normalized_text():
    from types import SimpleNamespace
    from app.features.assistant.compound_evidence import checked_records, numeric_dates
    from app.features.assistant.document_evidence import DocumentAnswerValidator, EvidenceQuote

    source = "Send the annual report to Terry Ross by 9 May 2029 using reference HR239."
    hit = SimpleNamespace(content=source, title="Annual review")
    quote = EvidenceQuote(hit, source)
    proof = EvidenceQuote(hit, numeric_dates(source))
    validator = DocumentAnswerValidator((proof,), 1800, 'Hạn nộp báo cáo?', translating=True)
    assert "09/05/2029" in checked_records([(quote, source)], validator)
    assert checked_records([(quote, source.replace("May", "June"))], validator) is None
    hit.content = "Do not " + source
    assert checked_records([(quote, source)], validator) is None


def test_user_role_is_not_a_requested_field_and_opening_is_not_closing():
    from app.features.assistant.compound_evidence import distinct_fields

    records = [(None, text) for text in (
        "The group is led by Alice Lee.", "Registration opens at 09:00 on 3 April 2029.",
        "Registration ends at 13:30 on 4 April 2029.", "Store invoices for 4 months after approval."
    )]
    query = "Mình đang phụ trách kế toán. Hạn đăng ký và thời gian lưu giữ hóa đơn là gì?"
    assert distinct_fields(records, query, False) == records[2:]
    assert distinct_fields(records, "Ai phụ trách và khi nào mở đăng ký?", False) == records[:2]


def test_each_source_must_have_one_unambiguous_assignment():
    from types import SimpleNamespace
    from app.features.assistant.compound_evidence import fields_by_source
    from app.features.assistant.document_evidence import EvidenceQuote

    def row(doc, text):
        return EvidenceQuote(SimpleNamespace(document_id=doc), text), text

    rows = [row(1, "The project is led by Jill Fox."), row(2, "The lab is led by Rob Ray.")]
    question = "Cho biết tên người phụ trách của từng dự án."
    assert fields_by_source(rows, question, False) == rows
    assert not fields_by_source(rows[:1] + [row(2, "No assignment.")], question, False)
    assert not fields_by_source(rows + [row(1, "The project is led by Tom Hill.")], question, False)
