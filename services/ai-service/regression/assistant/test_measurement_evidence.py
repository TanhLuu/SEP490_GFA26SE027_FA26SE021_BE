from types import SimpleNamespace

import pytest

from app.features.assistant.lookup_evidence import standalone_lookup
from app.features.assistant.measurement_evidence import conflicting_measurement, measurement_passages


def lookup(content, question):
    return measurement_passages([SimpleNamespace(document_id=1, chunk_index=0, content=content)], question)


@pytest.mark.parametrize('question', [
    'Thời gian xử lý MS421 là mấy phút?',
    'Phiếu MS421 cần bao nhiêu phút để xử lý?',
    'Xử lý MS421 mất bao lâu?',
])
def test_duration_preserves_identifier_and_action(question):
    source = 'Phiếu MS421 cần 35 phút để xử lý.'
    text = (f'Phiếu MS4210 cần 93 phút để xử lý. {source} Phiếu MS421 cần 28 phút để kiểm tra.\n'
            'Chuyển MS421 đến kho sau khi hoàn tất.')
    (quote, display), = lookup(text, question)
    assert quote.quote == display == source


def test_route_order_changes_the_answer():
    text = 'Chuyến KL231 đi từ A đến B mất 37 phút. Chuyến KL231 đi từ B đến A mất 44 phút.'
    assert lookup(text, 'KL231 đi từ B đến A mất mấy phút?')[0][1].endswith('44 phút.')


@pytest.mark.parametrize('question', [
    'Thời gian xử lý MS421 là mấy giờ?',
    'Thời gian xử lý MS42 là mấy phút?',
    'Thời gian kiểm tra MS421 là mấy phút?',
    'So sánh MS421 và MS422 mất bao lâu?',
    'MS421 mất bao lâu?',
])
def test_wrong_or_underspecified_measurement_goes_to_normal_review(question):
    assert not lookup('Phiếu MS421 cần 35 phút để xử lý.', question)


@pytest.mark.parametrize('source', [
    'Phiếu MS421 cần 35 phút để xử lý. Phiếu MS421 cần 63 phút để xử lý.',
    'Phiếu MS421 cần 35 phút để xử lý. Ngoại trừ ngày lễ.',
    'Phiếu MS421 cần 35 phút để xử lý. Tuy nhiên thời hạn có thể thay đổi.',
    'Phiếu MS421 cần 35 phút để xử lý. Nếu quá hạn cần báo cáo.',
    'Phiếu MS421 cần 35 phút để xử lý | Hồ sơ khác',
])
def test_ambiguous_or_qualified_measurement_requires_review(source):
    assert not lookup(source, 'Xử lý MS421 mất bao lâu?')


def test_conflicting_units_require_review_even_if_one_value_uses_requested_unit():
    text = 'Phiếu AB27 cần 45 phút để xử lý. Phiếu AB27 cần 2 giờ để xử lý.'
    assert not lookup(text, 'Xử lý AB27 mất mấy phút?')


def test_separate_warning_about_another_action_does_not_remove_the_exact_result():
    text = ('Máy KR510 cần 42 giây để khởi động.\n'
            'Mỗi lần làm mát KR510 cần 25 phút. Không dùng kết quả làm mát cho mục đích khác.')
    result = lookup(text, 'KR510 khởi động mất bao nhiêu giây?')
    assert result[0][1] == 'Máy KR510 cần 42 giây để khởi động.'
    assert not lookup(text, 'Làm mát KR510 mất mấy phút?')


def test_english_mass_keeps_exact_source_and_original_unit():
    text = 'Sample PP101 weighs 312 grams. Sample PP1011 weighs 13 kilograms.'
    (quote, answer), = lookup(text, 'Mẫu PP1011 nặng bao nhiêu?')
    assert answer == 'PP1011 nặng 13 kg.'
    assert quote.quote == 'Sample PP1011 weighs 13 kilograms.'
    assert not lookup(text, 'Mẫu PP1011 nặng mấy gam?')


def test_standalone_question_does_not_skip_comparison_or_explanation():
    assert standalone_lookup('Người tham gia có phải đóng phí không?')
    assert not standalone_lookup('So sánh các mức phí và giải thích cách xử lý thế nào?')
    assert not standalone_lookup('Tóm tắt văn bản này.')


def test_wrong_object_with_same_code_does_not_supply_duration():
    question = 'Thiết bị AB123 có thời lượng bao nhiêu giờ?'
    other = 'Lớp AB123 có thời lượng 28 giờ.'
    source = 'Thiết bị AB123 có thời lượng 15 giờ.'
    assert conflicting_measurement([SimpleNamespace(content=other)], question)
    assert not lookup(other, question)
    assert lookup(other + '\n' + source, question)[0][1] == source


def test_duration_includes_exception_on_following_line():
    source = 'Phiếu AX321 cần 40 phút để xử lý.\nNgoại trừ cuối tuần, khi đó phải chờ 90 phút.'
    (quote, display), = lookup(source, 'Phiếu AX321 cần bao nhiêu phút để xử lý?')
    assert quote.quote == display == source


def test_exception_in_next_chunk_uses_its_own_source_and_not_another_document():
    value = SimpleNamespace(document_id=1, chunk_index=1, content='Phiếu AX321 cần 40 phút để xử lý.')
    other = SimpleNamespace(document_id=2, chunk_index=2, content='Riêng ngày lễ cần 75 phút.')
    weekend = SimpleNamespace(document_id=1, chunk_index=2, content='Riêng cuối tuần cần 90 phút.')
    result = measurement_passages([weekend, other, value], 'Phiếu AX321 cần bao nhiêu phút để xử lý?')
    assert [(quote.hit, text) for quote, text in result] == [(value, value.content), (weekend, weekend.content)]


def test_unknown_type_does_not_suppress_normal_review():
    hit = SimpleNamespace(content='AB123 có thời lượng 28 giờ.')
    assert not conflicting_measurement([hit], 'Lớp AB123 có thời lượng bao nhiêu giờ?')


def test_multiple_conditions_stay_with_the_value_but_unrelated_text_is_excluded():
    excerpt = 'Phiếu AX321 cần 40 phút để xử lý.\nRiêng cuối tuần cần 90 phút.\nTrừ ngày lễ.'
    result = lookup(excerpt + '\nDanh sách khách mời.', 'Xử lý AX321 mất bao lâu?')
    assert result[0][1] == excerpt
