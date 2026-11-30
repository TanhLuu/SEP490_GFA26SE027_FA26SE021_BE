import unicodedata

import pytest
from docx import Document
from docx.oxml import OxmlElement
from docx.oxml.ns import qn

from app.core.config import Settings
from app.documents.models import DocumentError
from app.documents.service import extract_document
from tests.documents.files import docx_bytes, table_file, marked, set_row_gap


MIME = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"


def extracted(document):
    return extract_document(
        docx_bytes(document),
        "policy.docx",
        MIME,
        Settings(_env_file=None, AI_ENVIRONMENT="Test"),
    ).text


def test_no_header_table_retains_first_company_and_does_not_promote_it_to_a_column_label():
    document, _ = table_file(
        [["Công ty An Bình", "2.000.000 đồng"], ["Công ty Hòa Phát", "3.000.000 đồng"]]
    )
    text = extracted(document)
    assert "Cột A: Công ty An Bình | Cột B: 2.000.000 đồng" in text
    assert "Cột A: Công ty Hòa Phát | Cột B: 3.000.000 đồng" in text
    assert "Công ty An Bình: Công ty Hòa Phát" not in text


def test_unknown_textual_first_row_is_not_guessed_as_a_header():
    document, _ = table_file([["Hoa Ban", "Miền Bắc"], ["Hoa Mai", "Miền Nam"]])
    text = extracted(document)
    assert "Cột A: Hoa Ban | Cột B: Miền Bắc" in text
    assert "Hoa Ban: Hoa Mai" not in text


@pytest.mark.parametrize("explicit", [False, True])
def test_simple_headers_bind_each_company_to_its_own_fee(explicit):
    document, _ = table_file(
        [
            ["Doanh nghiệp", "Mức phí"],
            ["An Bình", "2.000.000 đồng"],
            ["Hòa Phát", "3.000.000 đồng"],
        ],
        explicit,
    )
    text = extracted(document)
    assert "Doanh nghiệp: An Bình | Mức phí: 2.000.000 đồng" in text
    assert "Doanh nghiệp: Hòa Phát | Mức phí: 3.000.000 đồng" in text


def test_explicit_arbitrary_header_names_are_supported_without_a_label_dictionary():
    document, _ = table_file([["Alpha", "Beta"], ["An Bình", "2.000.000 đồng"]], True)
    assert "Alpha: An Bình | Beta: 2.000.000 đồng" in extracted(document)


def test_bold_first_data_row_is_not_an_implicit_header():
    document, table = table_file(
        [["An Bình", "2.000.000 đồng"], ["Hòa Phát", "3.000.000 đồng"]]
    )
    for cell in table.rows[0].cells:
        for run in cell.paragraphs[0].runs:
            run.bold = True
    assert "Cột A: An Bình" in extracted(document)


@pytest.mark.parametrize("explicit", [False, True])
def test_horizontal_and_vertical_multirow_headers_keep_the_year_with_its_price(
    explicit,
):
    document, table = table_file(
        [
            ["Doanh nghiệp", "Hội phí", ""],
            ["", "", ""],
            ["An Bình", "2.000.000 đồng", "3.000.000 đồng"],
        ]
    )
    table.cell(0, 1).merge(table.cell(0, 2)).text = "Hội phí"
    table.cell(0, 0).merge(table.cell(1, 0)).text = "Doanh nghiệp"
    table.cell(1, 1).text = "2025"
    table.cell(1, 2).text = "2026"
    if explicit:
        marked(table.rows[0])
        marked(table.rows[1])
    text = extracted(document)
    assert "Doanh nghiệp: An Bình" in text
    assert "Hội phí / 2025: 2.000.000 đồng" in text
    assert "Hội phí / 2026: 3.000.000 đồng" in text


def test_full_width_table_title_does_not_replace_column_headers():
    document, table = table_file(
        [
            ["", "", ""],
            ["Doanh nghiệp", "Mức phí", "Ghi chú"],
            ["An Bình", "2.000.000 đồng", "Hằng năm"],
        ]
    )
    table.rows[0].cells[0].merge(table.rows[0].cells[2]).text = "Biểu phí năm 2026"
    text = extracted(document)
    assert "Biểu phí năm 2026 | Doanh nghiệp: An Bình | Mức phí: 2.000.000 đồng" in text
    assert "Biểu phí năm 2026: An Bình" not in text


def test_data_cell_merged_across_different_fields_is_not_assigned_to_each_field():
    document, table = table_file(
        [["Họ tên", "Chức vụ", "Mức phí"], ["", "", "2.000.000 đồng"]], True
    )
    table.rows[1].cells[0].merge(table.rows[1].cells[1]).text = "Thông tin chung"
    text = extracted(document)
    assert "Cột A-B (ô gộp): Thông tin chung" in text
    assert "Mức phí: 2.000.000 đồng" in text
    assert (
        "Họ tên: Thông tin chung" not in text and "Chức vụ: Thông tin chung" not in text
    )


def test_vertical_group_merge_applies_only_to_its_own_column_and_rows():
    document, table = table_file(
        [
            ["Đơn vị", "Doanh nghiệp", "Mức phí"],
            ["", "An Bình", "2.000.000 đồng"],
            ["", "Hòa Phát", "3.000.000 đồng"],
        ],
        True,
    )
    table.cell(1, 0).merge(table.cell(2, 0)).text = "Hiệp hội Hòa Bình"
    text = extracted(document)
    assert (
        "Đơn vị: Hiệp hội Hòa Bình | Doanh nghiệp: An Bình | Mức phí: 2.000.000 đồng"
        in text
    )
    assert (
        "Đơn vị: Hiệp hội Hòa Bình | Doanh nghiệp: Hòa Phát | Mức phí: 3.000.000 đồng"
        in text
    )


def test_missing_leading_grid_cell_does_not_shift_email_into_name():
    document, table = table_file(
        [
            ["Họ tên", "Email", "Mức phí"],
            ["", "contact@example.test", "2.000.000 đồng"],
        ],
        True,
    )
    table.rows[1]._tr.remove(table.rows[1]._tr.tc_lst[0])
    set_row_gap(table.rows[1], "gridBefore", 1)
    text = extracted(document)
    assert "Email: contact@example.test | Mức phí: 2.000.000 đồng" in text
    assert "Họ tên: contact@example.test" not in text


def test_missing_trailing_grid_cell_does_not_invent_a_fee():
    document, table = table_file(
        [["Họ tên", "Email", "Mức phí"], ["An Bình", "contact@example.test", ""]], True
    )
    table.rows[1]._tr.remove(table.rows[1]._tr.tc_lst[-1])
    set_row_gap(table.rows[1], "gridAfter", 1)
    line = [
        line for line in extracted(document).splitlines() if "Họ tên: An Bình" in line
    ][0]
    assert "Email: contact@example.test" in line and "Mức phí:" not in line


def test_duplicate_column_headers_retain_distinct_positions():
    document, _ = table_file(
        [
            ["Doanh nghiệp", "Mức phí", "Mức phí"],
            ["An Bình", "2.000.000 đồng", "3.000.000 đồng"],
        ],
        True,
    )
    text = extracted(document)
    assert "Mức phí [cột B]: 2.000.000 đồng" in text
    assert "Mức phí [cột C]: 3.000.000 đồng" in text


def test_empty_cell_is_preserved_without_becoming_zero_or_borrowing_another_value():
    document, _ = table_file(
        [["Doanh nghiệp", "Mức phí"], ["An Bình", ""], ["Hòa Phát", "3.000.000 đồng"]],
        True,
    )
    text = extracted(document)
    assert "Doanh nghiệp: An Bình | Mức phí: [trống]" in text
    assert "Doanh nghiệp: An Bình | Mức phí: 3.000.000" not in text


def test_repeated_header_row_is_not_emitted_as_a_data_record():
    document, _ = table_file(
        [
            ["Doanh nghiệp", "Mức phí"],
            ["An Bình", "2.000.000 đồng"],
            ["Doanh nghiệp", "Mức phí"],
            ["Hòa Phát", "3.000.000 đồng"],
        ],
        True,
    )
    text = extracted(document)
    assert "Doanh nghiệp: Doanh nghiệp" not in text
    assert "Doanh nghiệp: Hòa Phát" in text


def test_an_explicit_changed_header_block_keeps_the_following_rows_in_its_own_schema():
    document, table = table_file(
        [
            ["Doanh nghiệp", "Phí 2025"],
            ["An Bình", "2.000.000 đồng"],
            ["Doanh nghiệp", "Phí 2026"],
            ["An Bình", "3.000.000 đồng"],
        ],
        True,
    )
    marked(table.rows[2])
    text = extracted(document)
    assert "Phí 2025: 2.000.000 đồng" in text and "Phí 2026: 3.000.000 đồng" in text
    assert "Phí 2025: 3.000.000 đồng" not in text


def test_total_row_with_merged_description_does_not_reset_the_header():
    document, table = table_file(
        [
            ["Doanh nghiệp", "Ghi chú", "Mức phí"],
            ["An Bình", "Hội viên", "2.000.000 đồng"],
            ["", "", "2.000.000 đồng"],
        ],
        True,
    )
    table.rows[2].cells[0].merge(table.rows[2].cells[1]).text = "Tổng cộng"
    text = extracted(document)
    assert "Cột A-B (ô gộp): Tổng cộng | Mức phí: 2.000.000 đồng" in text


def test_nested_table_keeps_its_own_columns():
    document, outer = table_file([["Doanh nghiệp", "Ghi chú"], ["An Bình", ""]], True)
    nested = outer.cell(1, 1).add_table(rows=2, cols=2)
    nested.cell(0, 0).text = "Vai trò"
    nested.cell(0, 1).text = "Mức phí"
    marked(nested.rows[0])
    nested.cell(1, 0).text = "Hội viên"
    nested.cell(1, 1).text = "2.000.000 đồng"
    text = extracted(document)
    assert "Doanh nghiệp: An Bình" in text
    assert "Vai trò: Hội viên | Mức phí: 2.000.000 đồng" in text


def test_paragraph_table_and_following_condition_remain_in_document_order():
    document, table = table_file(
        [["Doanh nghiệp", "Mức phí"], ["An Bình", "2.000.000 đồng"]], True
    )
    document.add_paragraph("Ngoại lệ: không hoàn phí khi hủy sau hạn.")
    text = extracted(document)
    assert (
        text.index("Quy định hội phí")
        < text.index("Doanh nghiệp: An Bình")
        < text.index("Ngoại lệ:")
    )


def test_decomposed_vietnamese_header_is_recognized_without_changing_values():
    document, _ = table_file(
        [
            [
                unicodedata.normalize("NFD", "Doanh nghiệp"),
                unicodedata.normalize("NFD", "Mức phí"),
            ],
            ["An Bình", "2.000.000 đồng"],
        ]
    )
    assert "2.000.000 đồng" in extracted(document)


@pytest.mark.parametrize(
    "corruption", ["wide_span", "orphan_merge", "overfull_row", "missing_grid"]
)
def test_invalid_table_geometry_is_rejected_instead_of_guessing_column_relations(
    corruption,
):
    document, table = table_file(
        [["Doanh nghiệp", "Mức phí"], ["An Bình", "2.000.000 đồng"]], True
    )
    if corruption == "wide_span":
        span = OxmlElement("w:gridSpan")
        span.set(qn("w:val"), "1000000000")
        table.cell(1, 0)._tc.get_or_add_tcPr().append(span)
    elif corruption == "orphan_merge":
        merge = OxmlElement("w:vMerge")
        table.cell(0, 0)._tc.get_or_add_tcPr().append(merge)
    elif corruption == "overfull_row":
        set_row_gap(table.rows[1], "gridBefore", 2)
    else:
        table._tbl.remove(table._tbl.tblGrid)
    with pytest.raises(DocumentError):
        extracted(document)


def test_deeply_nested_tables_fail_with_a_document_error():
    document = Document()
    cell = document.add_table(rows=1, cols=1).cell(0, 0)
    for _ in range(18):
        cell = cell.add_table(rows=1, cols=1).cell(0, 0)
    cell.text = "Membership fee: 2000000 VND."
    with pytest.raises(DocumentError):
        extracted(document)


def test_blank_header_retains_its_grid_position_without_borrowing_a_neighbour_label():
    document, _ = table_file(
        [["Doanh nghiệp", "", "Mức phí"], ["An Bình", "Nội bộ", "2.000.000 đồng"]], True
    )
    assert (
        "Doanh nghiệp: An Bình | Cột B: Nội bộ | Mức phí: 2.000.000 đồng"
        in extracted(document)
    )


def test_header_only_table_does_not_invent_a_company_record():
    document, _ = table_file([["Doanh nghiệp", "Mức phí"]], True)
    text = extracted(document)
    assert "Doanh nghiệp | Mức phí" in text and "Doanh nghiệp:" not in text


def test_empty_table_does_not_create_indexable_column_placeholders():
    document = Document()
    document.add_table(rows=3, cols=2)
    with pytest.raises(DocumentError) as error:
        extracted(document)
    assert error.value.code == "AI_DOCUMENT_TEXT_NOT_FOUND"


def test_separate_tables_do_not_share_column_headers():
    document, _ = table_file(
        [["Doanh nghiệp", "Mức phí"], ["An Bình", "2.000.000 đồng"]], True
    )
    second = document.add_table(rows=2, cols=2)
    for row, values in zip(
        second.rows, [["Họ tên", "Chức vụ"], ["Nguyễn Thị Lan", "Chủ tịch"]]
    ):
        for cell, value in zip(row.cells, values):
            cell.text = value
    marked(second.rows[0])
    text = extracted(document)
    assert "Họ tên: Nguyễn Thị Lan | Chức vụ: Chủ tịch" in text
    assert "Mức phí: Chủ tịch" not in text


def test_whole_column_vertical_group_does_not_leak_past_its_merge_end():
    document, table = table_file(
        [
            ["Đơn vị", "Doanh nghiệp"],
            ["", "An Bình"],
            ["", "Hòa Phát"],
            ["Miền Nam", "Bình Minh"],
        ],
        True,
    )
    table.cell(1, 0).merge(table.cell(2, 0)).text = "Miền Bắc"
    text = extracted(document)
    assert "Đơn vị: Miền Nam | Doanh nghiệp: Bình Minh" in text
    assert "Đơn vị: Miền Bắc | Doanh nghiệp: Bình Minh" not in text


@pytest.mark.parametrize(
    "kind",
    [
        "legacy_horizontal",
        "nonempty_continuation",
        "invalid_merge_mode",
        "negative_span",
        "too_many_headers",
    ],
)
def test_ambiguous_or_invalid_merge_and_header_structures_fail_closed(kind):
    document, table = table_file(
        [["Doanh nghiệp", "Mức phí"], ["An Bình", "2.000.000 đồng"]], True
    )
    if kind == "legacy_horizontal":
        table.cell(1, 0)._tc.get_or_add_tcPr().append(OxmlElement("w:hMerge"))
    elif kind == "nonempty_continuation":
        table.cell(0, 0).merge(table.cell(1, 0)).text = "Doanh nghiệp"
        paragraph = table.rows[1]._tr.tc_lst[0].find(qn("w:p"))
        run = OxmlElement("w:r")
        text = OxmlElement("w:t")
        text.text = "Conflicting cell"
        run.append(text)
        paragraph.append(run)
    elif kind == "invalid_merge_mode":
        merge = OxmlElement("w:vMerge")
        merge.set(qn("w:val"), "surprise")
        table.cell(0, 0)._tc.get_or_add_tcPr().append(merge)
    elif kind == "negative_span":
        span = OxmlElement("w:gridSpan")
        span.set(qn("w:val"), "-1")
        table.cell(1, 0)._tc.get_or_add_tcPr().append(span)
    else:
        for _ in range(9):
            marked(table.add_row())
        marked(table.rows[1])
    with pytest.raises(DocumentError) as error:
        extracted(document)
    assert error.value.code == "AI_DOCUMENT_INVALID_FILE"
