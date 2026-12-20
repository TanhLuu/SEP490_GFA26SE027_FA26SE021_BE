from types import SimpleNamespace

import pytest

from app.features.assistant.policy_evidence import exact_annual_fee_comparison, exact_policy_passages, policy_question


@pytest.mark.parametrize(('question', 'kind'), [
    ('muon vao hoi can chuan bi gi', 'application'),
    ('Gia hạn hội viên tốn bao nhiêu tiền?', 'renewal'),
    ('Nếu hủy sau ngày 15/03/2027 thì có được hoàn phí không?', 'refund'),
    ('Ai phụ trách chương trình Summit?', 'person'),
    ('Giao dịch của tôi đã được hoàn phí chưa?', None),
    ('Muốn vào hội phải đóng phí bao nhiêu?', None),
    ('So sánh hội phí gia hạn và hội phí gia nhập, mỗi khoản bao nhiêu?', None),
    ('Hội phí gia nhập và gia hạn là bao nhiêu?', None),
    ('Hủy đúng ngày 31/02/2027 có được hoàn phí không?', None),
])
def test_document_policy_is_distinct_from_personal_status(question, kind):
    assert policy_question(question) == kind


def test_table_year_and_company_are_bound_to_the_same_cell():
    source = SimpleNamespace(content=(
        'Doanh nghiệp: Minh An | Hội phí / 2025: 7.000.000 đồng | Hội phí / 2027: 9.000.000 đồng\n'
        'Doanh nghiệp: An Phú | Hội phí / 2025: 2.000.000 đồng | Hội phí / 2027: 3.000.000 đồng'
    ))
    [(quote, display)] = exact_policy_passages((source,), 'Doanh nghiệp Minh An đóng hội phí năm 2027 bao nhiêu?')
    assert quote.hit is source
    assert quote.quote == source.content.splitlines()[0]
    assert '9.000.000' in display and '7.000.000' not in display and '3.000.000' not in display
    assert exact_policy_passages((source,), 'Minh An đóng hội phí năm 2025 và 2027 bao nhiêu?') == ()


def test_conflicting_role_statements_require_full_review():
    source = SimpleNamespace(content=(
        'Người phụ trách chương trình Summit là bà Lê Minh Anh.\n'
        'Người phụ trách chương trình Summit là ông Trần Đức Anh.'
    ))
    assert exact_policy_passages((source,), 'Ai phụ trách chương trình Summit?') == ()


def test_annual_fee_comparison_keeps_each_amount_bound_to_the_original_document():
    first = SimpleNamespace(external_document_id='a', content='Hội phí thường niên năm 2027 là 2.400.000 đồng.')
    second = SimpleNamespace(external_document_id='b', content='The annual membership fee for 2027 is 3,700,000 VND.')
    question = 'So sánh hội phí thường niên năm 2027 trong tất cả tài liệu đã chọn.'

    [(a, first_display), (b, second_display)] = exact_annual_fee_comparison((first, second), question, ('a', 'b'))
    assert a.quote == first.content and '2.400.000' in first_display
    assert b.quote == second.content and second_display == 'Hội phí thường niên năm 2027: 3,700,000 VND.'
    assert exact_annual_fee_comparison((first, second), question, ('a', 'b', 'missing')) == ()


def test_comparison_does_not_shortcut_a_fee_with_an_additional_condition():
    first = SimpleNamespace(external_document_id='a',
        content='Hội phí thường niên năm 2027 là 2.400.000 đồng. Chỉ áp dụng cho hạng Vàng.')
    second = SimpleNamespace(external_document_id='b', content='The annual membership fee for 2027 is 3,700,000 VND.')
    question = 'So sánh hội phí thường niên năm 2027 trong tất cả tài liệu đã chọn.'

    assert exact_annual_fee_comparison((first, second), question, ('a', 'b')) == ()
