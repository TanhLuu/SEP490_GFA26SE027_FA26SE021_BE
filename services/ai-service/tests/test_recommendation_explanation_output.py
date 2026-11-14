import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.output_validation import RecommendationExplanationOutputValidator

EVIDENCE = ('[SUBJECT DATA]\n"Cung cấp dịch vụ kế toán thuế trọn gói; 3000000.00 VND mỗi tháng; tối thiểu 3 tháng"\n'
            '[END SUBJECT DATA]\n[CANDIDATE DATA]\n{"rank":1,"score":0.80123,"display_name":"Doanh nghiệp 10",'
            '"profile_text":"Cần mua dịch vụ kế toán; 325000.00 VND tổng; cần từ 2026-11-21"}\n[END CANDIDATE DATA]')


def validator():
    return RecommendationExplanationOutputValidator(2000, ErrorCode.EXPLANATION_INVALID_RESPONSE, evidence=EVIDENCE)


def test_grounded_explanation_with_names_and_quoted_numbers_passes():
    text = ("Bài của doanh nghiệp bạn cung cấp dịch vụ kế toán thuế trọn gói với giá 3.000.000 đồng mỗi tháng. "
            "Doanh nghiệp 10 đang cần mua dịch vụ kế toán, ngân sách tổng 325.000 đồng, cần từ 21/11/2026. "
            "Độ liên quan 0,80; hai bên tính giá khác nhau nên cần trao đổi thêm về phạm vi công việc.")
    assert validator().validate(text) == text


@pytest.mark.parametrize("text", [
    "Nhận xét từ [SUBJECT] đến [CANDIDATE]: hai bên cùng quan tâm tới dịch vụ kế toán thuế cho doanh nghiệp.",
    "Bài SUBJECT đề cập tới dịch vụ kế toán thuế trọn gói, đối tác cần mua dịch vụ kế toán cho doanh nghiệp.",
])
def test_internal_labels_are_rejected(text):
    with pytest.raises(ExecutionError) as error:
        validator().validate(text)
    assert error.value.code == ErrorCode.EXPLANATION_INVALID_RESPONSE


def test_invented_amount_is_rejected():
    text = "Doanh nghiệp 10 có nhu cầu mua dịch vụ kế toán từ 19 tỷ đồng tổng cộng, phù hợp với bài của doanh nghiệp bạn."
    with pytest.raises(ExecutionError):
        validator().validate(text)


def test_repair_hint_names_the_rules():
    hint = validator().repair_instruction
    assert "SUBJECT" in hint and "con số" in hint


def test_bracketed_name_from_the_data_is_allowed():
    evidence = EVIDENCE.replace('"Doanh nghiệp 10"', '"[DEMO G2] Doanh nghiệp 10"')
    text = "[DEMO G2] Doanh nghiệp 10 đang cần mua dịch vụ kế toán, phù hợp với bài của doanh nghiệp bạn."
    checker = RecommendationExplanationOutputValidator(2000, ErrorCode.EXPLANATION_INVALID_RESPONSE, evidence=evidence)
    assert checker.validate(text) == text
