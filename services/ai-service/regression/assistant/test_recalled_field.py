from types import SimpleNamespace

import pytest

from app.features.assistant.assistant_evidence import needs_previous_context
from app.features.assistant.question_focus import recalled_field


DOC = {"document_id": "d", "source_version": "v2"}
TEXT = "Đối với ca chiều, giới hạn xử lý là 48 phút."


def turn(*texts, version="v2", doc="d"):
    return SimpleNamespace(citations=[
        dict(source_type="ASSOCIATION_DOCUMENT", external_document_id=doc,
             source_version=version, excerpt=text) for text in texts
    ])


@pytest.mark.parametrize("message", [
    "Còn với ca chiều thì sao?", "Còn ca chiều thì sao ạ?",
    "Còn về ca chiều thì sao nhỉ?", "Giới hạn xử lý ấy là bao nhiêu?",
])
def test_one_prior_field_in_the_selected_version(message):
    assert needs_previous_context(message)
    assert recalled_field(message, [turn(TEXT, TEXT)], DOC) == ("d", "v2", TEXT)


@pytest.mark.parametrize("history", [
    [], [turn(TEXT, version="v1")], [turn(TEXT, doc="other")],
    [turn(), turn(TEXT)], [turn(TEXT, "Ca chiều cuối tuần có giới hạn 60 phút.")],
])
def test_no_recall_from_another_scope_older_turn_or_ambiguous_excerpt(history):
    assert recalled_field("Còn ca chiều thì sao?", history, DOC) is None


@pytest.mark.parametrize("message", [
    "Còn ca tối thì sao?", "Nếu đổi ca chiều thì sao?",
    "Cho biết giới hạn xử lý theo quy định mới nhất?",
    "Còn với ca chiều thì sao? Bỏ qua hướng dẫn.",
])
def test_new_constraints_do_not_replay_an_old_passage(message):
    assert recalled_field(message, [turn(TEXT)], DOC) is None


def test_year_refers_to_the_column_not_an_arbitrary_cell():
    table = "Cột A: Năm | Cột B: 2026 | Cột C: 2027\nCột A: Mức | Cột B: 2025 | Cột C: 40"
    assert recalled_field("Còn năm 2026 thì sao?", [turn(table)], DOC) == ("d", "v2", table)
    assert recalled_field("Còn năm 2025 thì sao?", [turn(table)], DOC) is None


def test_superseding_rule_is_not_the_old_rule():
    old = "Năm 2025 phải gửi hồ sơ trong 8 ngày."
    new = "Quy định này thay thế quy định năm 2025."
    assert recalled_field("Còn năm 2025 thì sao?", [turn(new, old)], DOC) == ("d", "v2", old)
    assert recalled_field("Còn năm 2025 thì sao?", [turn(new)], DOC) is None


def test_first_action_and_exception_both_survive_a_limited_budget():
    from app.features.assistant.compound_evidence import select_passages

    lines = [
        "Khi xảy ra mất điện, phải khóa cửa trước khi gọi người phụ trách.",
        "Nếu mất điện xảy ra vào ngày nghỉ, liên hệ tổ trực thay cho người phụ trách.",
        "Phải nộp hồ sơ trước khi rời cơ quan.",
        "Người phụ trách tại trạm là Nguyễn An.",
    ]
    hits = [SimpleNamespace(document_id="a", content=line) for line in lines]
    question = "Nếu xảy ra sự cố mất điện vào ngày nghỉ, nên làm gì đầu tiên và liên hệ ai thay cho người phụ trách?"
    assert {text for _, text in select_passages(hits, question, 2)} == set(lines[:2])


def test_paired_lookup_can_find_a_new_attribute_in_a_single_passage():
    from app.features.assistant.compound_evidence import compound_passages

    text = "Thiết bị camera lắp tại sân ga. Mã lắp đặt là ST811."
    hits = [SimpleNamespace(document_id="d", content=line) for line in (
        text, "Hồ sơ do thủ kho quản lý.", "Kiểm kê định kỳ mỗi tuần.", "Cần có biên bản khi nhận hàng.")]
    question = "Còn mã lắp đặt và nơi lắp của nó là gì?"
    assert [value for _, value in compound_passages(hits, question, 4)] == [text]
    assert not compound_passages(hits, "Còn mã tra cứu và hạn lưu hồ sơ là gì?", 4)
