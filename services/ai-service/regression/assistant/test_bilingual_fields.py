from types import SimpleNamespace

import pytest

from app.core.vietnamese_policy import is_vietnamese_prose
from app.features.assistant.bilingual_fields import bilingual_fields
from app.features.assistant.compound_evidence import protect_names


def hit(text, doc=1):
    return SimpleNamespace(document_id=doc, content=text, title='Hướng dẫn')


@pytest.mark.parametrize('name', ["Nora O'Neill", 'Dương Minh Anh', 'François Leclerc', 'Anne-Marie King', 'Léo D’Angelo'])
def test_preserve_spelling_and_cite_the_matching_line(name):
    source = f'Coordinator: {name}. Địa điểm: Đà Nẵng.'
    rows = bilingual_fields([hit(source)], 'Ai điều phối và địa điểm ở đâu?', 2)
    assert [text for _, text in rows] == [f'Điều phối viên: {name}.', 'Địa điểm: Đà Nẵng.']
    assert all(q.quote == source and is_vietnamese_prose(text) for q, text in rows)


def test_ambiguous_or_incomplete_lookups_defer():
    rows = [hit('Coordinator: Alex Bell\nĐiều phối viên: Nguyễn Tú')]
    assert not bilingual_fields(rows, 'Ai điều phối?', 2)
    assert not bilingual_fields(rows[:1], 'Điện thoại điều phối viên?', 2)
    assert not bilingual_fields([hit('Coordinator: Alex Bell')], 'Ai điều phối và địa điểm ở đâu?', 2)
    assert not bilingual_fields([hit('Coordinator: Alex Bell'), hit('Venue: Lake View', 2)],
                                'Ai điều phối và địa điểm của từng tài liệu?', 5)


def test_do_not_mix_dates_or_sources():
    rows = [hit('Cột A: Deadline | Cột B: 9 March 2029'), hit('Hạn nộp: 31/03/2031', 2)]
    result = bilingual_fields(rows, 'Hạn nộp từng tài liệu là gì?', 2)
    assert [(q.hit.document_id, t) for q,t in result] == [(1,'Hạn nộp: 09/03/2029.'),(2,'Hạn nộp: 31/03/2031.')]
    assert not bilingual_fields(rows, 'Hạn nộp từng tài liệu là gì?', 1)


def test_unmodified_name_is_not_a_pass_for_english_prose():
    assert not is_vietnamese_prose("Please send your application to Nora O'Neill.")
    assert protect_names('Send reports to Lê Phương Anh.') == ('Send reports to ZX1Z.', {'ZX1Z': 'Lê Phương Anh'})


def test_qualified_restriction_must_not_lose_an_exception():
    question = 'Doanh nghiệp có được công bố dữ liệu không?'
    text = 'The company must not publish the data without prior written consent.'
    assert 'không được' in bilingual_fields([hit(text)], question, 1)[0][1]
    assert not bilingual_fields([hit(text[:-1] + ' unless ordered by law.')], question, 1)


@pytest.mark.parametrize(('source', 'answer', 'allowed'), [
    ('On Saturdays the limit is 17.', 'Thứ bảy, giới hạn là 17.', True),
    ('On Saturdays the limit is 17.', 'Chủ nhật, giới hạn là 17.', False),
    ('Every Friday the office closes early.', 'Văn phòng đóng sớm.', False),
    ('On Fridays and Sundays', 'Chủ nhật và thứ sáu', False),
    ('On Wednesdays and Thursdays', 'Thứ tư và thứ năm', True),
    ('On weekdays', 'Ngày làm việc', True),
])
def test_preserve_days_in_source_order(source, answer, allowed):
    from app.features.assistant.document_evidence import consistent_weekdays
    assert consistent_weekdays(source, answer) is allowed


def test_coordinator_is_not_an_article_reference():
    from app.features.assistant.document_sections import section_request
    assert section_request('Điều phối viên là ai và mã tham chiếu là gì?') is None
    assert section_request('Điều 12 quy định gì?').numbered


def test_citation_instruction_does_not_add_a_field():
    docs = [hit('Deadline: 7 May 2031'), hit('Hạn nộp: 13/05/2031', 2)]
    query = 'Cho biết hạn nộp của mỗi hồ sơ và ghi rõ nguồn.'
    assert len(bilingual_fields(docs, query, 2)) == 2
    assert not bilingual_fields(docs, 'Cho biết hạn nộp và địa điểm của từng hồ sơ.', 5)
