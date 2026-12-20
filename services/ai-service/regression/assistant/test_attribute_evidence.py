from types import SimpleNamespace

import pytest

from app.core.vietnamese_policy import is_vietnamese_prose
from app.features.assistant.attribute_evidence import english_focus, exact_attributes
from app.features.assistant.english_terms import english_prose
from app.features.assistant.table_evidence import roster_request


def hit(content, doc=1):
    return SimpleNamespace(content=content, document_id=doc)


def test_compound_ids_keep_labels_and_verbatim_sources():
    source = hit('Course ID: CS34XY02\nClass Code: B12')
    answers = exact_attributes([source], 'Mã môn học và mã lớp là gì?')
    assert [text for _, text in answers] == ['Mã môn học: CS34XY02.', 'Mã lớp: B12.']
    assert all(quote.quote in source.content and is_vietnamese_prose(text) for quote, text in answers)


@pytest.mark.parametrize('sources', [
    [hit('Product ID: X1'), hit('Product ID: X2', 2)],
    [hit('Product ID: X1\nProduct Code: X2')],
    [hit('[Product ID: X1]\nKhông có mã.')],
    [hit('Old Product ID: X2')],
])
def test_no_direct_id_for_ambiguous_or_unrelated_sources(sources):
    assert not exact_attributes(sources, 'Mã sản phẩm là gì?')


def test_no_incomplete_pair():
    assert not exact_attributes([hit('Order ID: AB01')], 'Mã đơn hàng và mã khách hàng là gì?')


def test_role_scope_does_not_absorb_filters():
    assert roster_request('Nhóm dự án gồm những ai và ai là trưởng nhóm?') == 'team'
    assert roster_request('Ai là giảng viên hướng dẫn dự án?') == 'giang vien huong dan'
    assert not roster_request('Ai là trưởng nhóm dự án tại Đà Nẵng?')


def test_technical_terms_do_not_whitelist_english_prose():
    assert is_vietnamese_prose('Mỗi sprint kéo dài bao nhiêu tuần?')
    assert not is_vietnamese_prose('How long does a sprint last?')
    assert english_prose('The duration of a cycle is 3–4 weeks.')


def test_anchor_keeps_matching_clause_only():
    text = 'AB14\nThe deadline is 7 days from receipt.\nAB15\nThe deadline is 5 days from receipt.'
    quotes = english_focus([hit(text)], 'Theo AB15, thời hạn bao nhiêu ngày?')
    assert [q.quote for q in quotes] == ['AB15\nThe deadline is 5 days from receipt.']


def test_no_shortcut_for_exception():
    source = hit('The deadline is 7 days from receipt.\nExcept for holidays.')
    assert not english_focus([source], 'Thời hạn bao nhiêu ngày?')


def test_versions_must_be_unambiguous():
    assert exact_attributes([hit('Python 3.12')], 'Phiên bản Python là bao nhiêu?')[0][1] == 'Phiên bản 3.12.'
    assert not exact_attributes([hit('Python 3.12\nPython 3.11')], 'Phiên bản Python là bao nhiêu?')


@pytest.mark.parametrize('question,line,expected', [
    ('Mỗi sprint kéo dài bao nhiêu tuần?', 'We work in 3-week sprints.', '3 tuần'),
    ('Mỗi sprint kéo dài bao nhiêu tuần?', 'We no longer work in 3-week sprints.', None),
    ('Công cụ nào dùng để kiểm thử tải?', 'Load tests are performed using Locust.', 'Locust'),
    ('Công cụ nào dùng để kiểm thử tải?', 'Unit tests are run with pytest.', None),
    ('Mỗi module cần tối thiểu bao nhiêu ca kiểm thử tích hợp?',
     'Integration tests: at least 9 test cases per module.', '9 ca'),
    ('Mỗi module cần tối thiểu bao nhiêu ca kiểm thử đơn vị?',
     'Integration tests: at least 9 test cases per module.', None),
    ('Công sức phân bổ là bao nhiêu ngày công?', 'Allocated effort (man-days): 87', '87 ngày công'),
])
def test_metric_must_agree_with_subject_and_unit(question, line, expected):
    found = exact_attributes([hit(line)], question)
    if expected is None:
        assert not found
    else:
        assert expected in found[0][1]
        assert found[0][0].quote in line


def test_mixed_language_count_units_preserve_values():
    from app.features.assistant.document_evidence import translated_units

    assert translated_units('12 pages, 3 documents mỗi association') == '12 trang, 3 tài liệu mỗi hiệp hội'
    assert translated_units('7 days, 4 hours') == '7 ngày, 4 giờ'
    assert translated_units('Unknown documents') == 'Unknown documents'
