"""Each sentence of the model is kept only while it says the same thing as the point it was given."""
import json

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement.member_assessment import MAX_SENTENCE, MemberAssessmentOutputValidator

INSIGHT = "Điểm cần chú ý nhất là việc trả lời khảo sát, biểu quyết đã dừng lại"
FOCUS = {"topic": "COMMUNITY", "situation": "tháng trước tham gia 3 khảo sát, biểu quyết nhưng 30 ngày qua không tham gia khảo sát, biểu quyết nào",
    "action": "Nhắc hội viên trả lời khảo sát “Nhu cầu đào tạo” trước ngày 09/01/2027", "occasion": "Nhu cầu đào tạo"}
FACTS = {"company_name": "Công ty Minh Bạch", "care": {"insights": [INSIGHT], "focus": [FOCUS]}}


def shown(observation=INSIGHT, action=FOCUS["action"], reason=FOCUS["situation"]):
    value = json.loads(MemberAssessmentOutputValidator(FACTS, 3000).validate(json.dumps(
        {"observations": [observation], "suggested_actions": [{"action": action, "reason": reason}]}, ensure_ascii=False)))
    return value["observations"][0], value["suggested_actions"][0]


def test_a_natural_rewording_is_kept():
    observation, suggestion = shown("Cần chú ý nhất là hội viên đã dừng lại việc trả lời khảo sát, biểu quyết",
        "Nên nhắc hội viên trả lời khảo sát “Nhu cầu đào tạo” trước ngày 09/01/2027",
        "30 ngày qua hội viên không tham gia khảo sát, biểu quyết nào, trong khi tháng trước tham gia 3")

    assert observation == "Cần chú ý nhất là hội viên đã dừng lại việc trả lời khảo sát, biểu quyết."
    assert suggestion == ("Nên nhắc hội viên trả lời khảo sát “Nhu cầu đào tạo” trước ngày 09/01/2027, vì 30 ngày qua hội viên không "
        "tham gia khảo sát, biểu quyết nào, trong khi tháng trước tham gia 3.")


@pytest.mark.parametrize("changed", [
    "Điểm cần chú ý nhất là việc trả lời khảo sát, biểu quyết đã tăng lên",  # another direction
    "Điểm cần chú ý nhất là việc trả lời khảo sát, biểu quyết không dừng lại",  # the reverse
    "Điểm cần chú ý nhất là việc dự sự kiện đã dừng lại",  # another activity
    "Điểm cần chú ý nhất là việc trả lời khảo sát, biểu quyết đã dừng lại hai tháng",  # a figure in words
    "Điểm cần chú ý nhất là việc trả lời khảo sát, biểu quyết đã dừng lại vì công ty gặp khó khăn tài chính và thiếu nhân sự",  # a guess
    "The member stopped answering surveys and votes",
    "Điểm cần chú ý " + "nhất là việc trả lời khảo sát " * 12,  # rambling until cut off
])
def test_a_sentence_that_says_something_else_is_replaced_by_the_point(changed):
    assert len(changed) < MAX_SENTENCE or changed.endswith("khảo sát ")
    assert shown(changed)[0] == INSIGHT + "."


def test_the_comparison_with_last_month_is_not_turned_around():
    point = "Hội viên đang tích cực hơn tháng trước, rõ nhất là việc dự sự kiện"
    facts = {"care": {"insights": [point], "focus": [FOCUS]}}

    def observation(text):
        return json.loads(MemberAssessmentOutputValidator(facts, 3000).validate(json.dumps({"observations": [text],
            "suggested_actions": [{"action": FOCUS["action"], "reason": FOCUS["situation"]}]})))["observations"][0]
    assert observation("Tháng trước hội viên đã tích cực hơn, rõ nhất là việc dự sự kiện") == point + "."
    assert observation("Hội viên tích cực hơn so với tháng trước, rõ nhất là dự sự kiện").startswith("Hội viên tích cực hơn so với")


def test_the_name_of_an_activity_is_always_quoted_the_same_way():
    assert "khảo sát “Nhu cầu đào tạo” trước" in shown(action="Nên nhắc hội viên trả lời khảo sát 'nhu cầu đào tạo' trước ngày 09/01/2027")[1]


@pytest.mark.parametrize("action,reason", [
    ("Nhắc hội viên trả lời khảo sát trước ngày 09/01/2027", FOCUS["situation"]),  # the name is lost
    ("Nhắc hội viên trả lời khảo sát “Nhu cầu đào tạo” sớm", FOCUS["situation"]),  # the date is lost
    (FOCUS["action"], "việc này giúp hội viên gắn bó hơn với hiệp hội"),  # a benefit in place of the reason
    (FOCUS["action"], "tháng trước tham gia 8 khảo sát, biểu quyết nhưng 30 ngày qua không tham gia khảo sát, biểu quyết nào"),
])
def test_a_suggestion_keeps_its_name_date_and_real_reason(action, reason):
    assert shown(action=action, reason=reason)[1] == f"{FOCUS['action']}, vì {FOCUS['situation']}."


def test_answers_of_another_shape_are_refused():
    with pytest.raises(ExecutionError) as error:
        MemberAssessmentOutputValidator(FACTS, 3000).validate('{"observations": ["a"], "suggested_actions": ["b"]}')
    assert error.value.code == ErrorCode.ENGAGEMENT_INVALID_RESPONSE
