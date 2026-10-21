"""Closing registration is an end marker even without repeating đăng ký."""
import pytest
from app.services.temporal_evidence import supported_temporals
from app.services.output_validation import AssistantOutputValidator,EvidenceBoundOutputValidator
from app.services.errors import ExecutionError

SOURCE=('Hạn đăng ký chương trình từ 08:00 ngày 21/10/2026 đến 17:00 ngày 28/10/2026. '
    'Buổi kết nối diễn ra trực tuyến từ 09:00 đến 11:30 ngày 05/11/2026, múi giờ Việt Nam UTC+7.')


@pytest.mark.parametrize('closing',['đóng lúc','đóng đăng ký lúc','kết thúc lúc'])
def test_correct_closing_binding_after_opening_in_same_sentence(closing):
    text=('Chương trình mở đăng ký từ 08:00 ngày 21/10/2026 và '+closing+' 17:00 ngày 28/10/2026. '
        'Buổi kết nối diễn ra trực tuyến từ 09:00 đến 11:30 ngày 05/11/2026, múi giờ Việt Nam UTC+7.')
    assert supported_temporals(text,SOURCE)
    assert EvidenceBoundOutputValidator(AssistantOutputValidator(2000),1,SOURCE).validate(text)==text


@pytest.mark.parametrize('text',[
    'Chương trình đóng lúc 08:00 ngày 21/10/2026.',
    'Chương trình mở đăng ký từ 17:00 ngày 28/10/2026.',
    'Chương trình đóng đăng ký lúc 17:00 ngày 21/10/2026.',
])
def test_swapped_closing_or_opening_binding_still_fails(text):
    assert not supported_temporals(text,SOURCE)
    with pytest.raises(ExecutionError):EvidenceBoundOutputValidator(AssistantOutputValidator(2000),1,SOURCE).validate(text)


def test_currency_dong_is_not_a_closing_verb():
    text='Phí là 0 đồng, buổi kết nối diễn ra lúc 09:00 ngày 05/11/2026.'
    source=SOURCE+' Phí là 0 đồng.'
    assert supported_temporals(text,source)
    assert EvidenceBoundOutputValidator(AssistantOutputValidator(2000),1,source).validate(text)==text
