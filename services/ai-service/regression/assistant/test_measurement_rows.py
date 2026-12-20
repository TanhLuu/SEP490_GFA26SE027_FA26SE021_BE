from types import SimpleNamespace

import pytest

from app.features.assistant.table_evidence import measurement_row
from app.features.assistant.structured_reading import preserves_scope


HEADER = "Cột A: Device | Cột B: Mass (kg) | Cột C: Power (W)"
ROW = "Cột A: Atlas | Cột B: 21 | Cột C: 50"
QUESTION = "Có người nhầm với Vega. Trong bảng, công suất và khối lượng của Atlas là bao nhiêu?"


def test_measurements_follow_named_columns_and_final_subject():
    hit = SimpleNamespace(content="\n".join([HEADER, ROW.replace("Atlas", "Vega"), ROW]))
    (quote, text), = measurement_row([hit], QUESTION)
    assert quote.quote == ROW
    assert text == "Thiết bị Atlas — khối lượng: 21 kg; công suất: 50 W."


@pytest.mark.parametrize("lines", [
    [ROW], [HEADER, "Hết bảng", ROW], [HEADER, ROW, ROW.replace("50", "40")],
    [HEADER.replace("(W)", ""), ROW], [HEADER, ROW.replace("21", "N/A")],
])
def test_measurements_require_a_unique_numeric_row_with_units(lines):
    assert measurement_row([SimpleNamespace(content="\n".join(lines))], QUESTION) == ()


def test_translation_cannot_introduce_a_material():
    assert not preserves_scope("A sealed container.", "Một hộp thủy tinh được niêm phong.")
    assert preserves_scope("A sealed glass container.", "Một hộp thủy tinh được niêm phong.")


def test_parallel_measurements_require_a_matching_row_in_every_selected_document():
    from app.features.assistant.table_evidence import parallel_measurements
    hits = [SimpleNamespace(external_document_id=i, content=HEADER + "\n" + ROW.replace("50", str(50+i)))
            for i in (1, 2, 3)]
    q = "So sánh công suất và khối lượng của Atlas trong các bảng."
    assert not parallel_measurements(hits, q, (1, 4))
    found = parallel_measurements(hits, q, (2, 1))
    assert [(quote.hit.external_document_id, value.split()[-2]) for quote, value in found] == [(2, "52"), (1, "51")]


def test_alternative_cannot_drop_the_citation_requirement():
    original = "A result with citations or an insufficient-evidence message."
    assert not preserves_scope(original, "Có kết quả hoặc báo thiếu dữ liệu.")
    assert preserves_scope(original, "Có kết quả kèm trích dẫn hoặc báo thiếu dữ liệu.")


def test_calendar_scope_and_single_alternative_are_not_conflated():
    assert not preserves_scope("Weekend passes are free.", "Miễn phí vé thứ bảy.")
    assert preserves_scope("Weekend passes are free.", "Miễn phí vé cuối tuần.")
    assert preserves_scope("Report with citations or an insufficient-evidence reply.",
                           "Không đủ dữ liệu.", alternative_only=True)


def test_absence_requires_both_business_identifiers_to_be_missing():
    from app.features.assistant.requested_fact import missing_fact
    question = "Mã số thuế và website công ty là gì?"
    assert missing_fact(question, [SimpleNamespace(content="Tổng quan công ty")])
    for value in ("www.example.org", "Tax number 38242032", "Mã số thuế không công bố"):
        assert not missing_fact(question, [SimpleNamespace(content=value)])


def test_duration_translation_keeps_units_for_reported_figures():
    source = "Keep drafts for 90 calendar days and masters for 5 years."
    assert preserves_scope(source, "Giữ bản gốc 5 năm.")
    assert not preserves_scope("Review takes 8 days. Renewal takes 3 days.", "Duyệt bảy ngày. Gia hạn 3 ngày.")
    assert preserves_scope(source, "Giữ bản nháp 90 ngày và bản gốc 5 năm.")
    assert not preserves_scope(source, "Giữ bản nháp 90 năm và bản gốc 5 ngày.")
    assert not preserves_scope(source, "Giữ bản nháp 90 ngày và bản gốc 5 nam.")


def test_standalone_deadline_is_not_an_extension():
    assert not preserves_scope("The deadline is 2 weeks.", "Được thêm 2 tuần.")
    assert preserves_scope("The deadline is extended by 2 weeks.", "Được thêm 2 tuần.")


def test_past_rejection_is_not_pending():
    assert not preserves_scope("The proposal was rejected.", "Đề xuất chưa xử lý.")
    assert preserves_scope("The proposal was rejected.", "Đề xuất bị từ chối.")


def test_timetable_keeps_qualifiers_on_their_own_clock_times():
    source = "Morning tours start at 09:30. Weekend tours start at 16:20."
    assert preserves_scope(source, "Chuyến sáng lúc 09:30. Chuyến cuối tuần lúc 16:20.")
    assert not preserves_scope(source, "Chuyến sáng lúc 09:30.")
    assert not preserves_scope(source, "Chuyến cuối tuần lúc 09:30. Chuyến sáng lúc 16:20.")


def test_delivery_does_not_imply_inventory():
    assert not preserves_scope("Keep for 8 weeks after delivery.", "Lưu 8 tuần sau khi bàn giao danh mục.")
    assert preserves_scope("Keep the inventory for 8 weeks.", "Lưu danh mục 8 tuần.")


def test_rejection_belongs_to_specific_time():
    source = "Doors open at 09:00. The proposal for 10:00 was rejected."
    assert preserves_scope(source, "Mở lúc 09:00. Đề xuất 10:00 bị từ chối.")
    assert not preserves_scope(source, "Đề xuất 09:00 bị từ chối. Mở lúc 10:00.")


def test_literal_duration_pairs_cannot_swap_or_collapse():
    source = "Drafts last 3 days. Copies last 6 days."
    assert preserves_scope(source, "Bản nháp giữ 3 ngày. Bản sao giữ 6 ngày.")
    assert not preserves_scope(source, "Bản nháp giữ 6 ngày. Bản sao giữ 3 ngày.")
    assert not preserves_scope("A lasts 3 days. B lasts 3 days.", "A giữ 3 ngày.")


def test_explicit_device_needs_no_table_keyword_but_requires_unique_source():
    hit = SimpleNamespace(content=HEADER + "\n" + ROW)
    q = "Thiết bị Atlas có khối lượng và công suất bao nhiêu?"
    assert measurement_row([hit], q)[0][0].quote == ROW
    assert not measurement_row([hit], q.replace("Atlas", "AtlasPro"))
    assert not measurement_row([hit], q.replace("khối lượng", "giá, khối lượng"))
    assert not measurement_row([hit], q.replace("Atlas", "Atlas hoặc Vega") +
                               " So sánh công suất và khối lượng hai thiết bị.")
