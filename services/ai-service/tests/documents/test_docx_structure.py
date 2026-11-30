"""Keep numbering/referenced qualifications; fail closed when semantics are unknown."""

import pytest
from docx import Document
from docx.enum.style import WD_STYLE_TYPE
from docx.oxml.ns import qn

from app.core.config import Settings
from app.documents.models import DocumentError
from app.documents.service import extract_document
from tests.documents.files import docx_bytes
from tests.documents.word_structure import (
    define_list,
    element,
    listed,
    reference,
    with_notes,
)


MIME = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"


def extracted(document=None, data=None):
    return extract_document(
        data if data is not None else docx_bytes(document),
        "policy.docx",
        MIME,
        Settings(_env_file=None, AI_ENVIRONMENT="Test"),
    ).text


def test_builtin_list_number_style_is_kept_and_resumes_after_plain_paragraph():
    document = Document()
    document.add_paragraph("Nộp giấy đăng ký.", style="List Number")
    document.add_paragraph("Ghi chú về hồ sơ.")
    document.add_paragraph("Nộp đơn gia nhập.", style="List Number")
    text = extracted(document)
    assert "1. Nộp giấy đăng ký." in text and "2. Nộp đơn gia nhập." in text


def test_nested_levels_restart_after_parent_and_do_not_confuse_sibling_items():
    document = Document()
    define_list(
        document,
        [
            {"numFmt": "decimal", "lvlText": "%1."},
            {"numFmt": "decimal", "lvlText": "%1.%2)"},
        ],
    )
    for value, level in [
        ("Hồ sơ", 0),
        ("Giấy đăng ký", 1),
        ("Đơn gia nhập", 1),
        ("Thanh toán", 0),
        ("Hội phí", 1),
    ]:
        listed(document, value, level)
    text = extracted(document)
    for value in (
        "1. Hồ sơ",
        "1.1) Giấy đăng ký",
        "1.2) Đơn gia nhập",
        "2. Thanh toán",
        "2.1) Hội phí",
    ):
        assert value in text


def test_start_override_and_separate_list_instances_keep_independent_counters():
    document = Document()
    define_list(document, [{"numFmt": "decimal", "lvlText": "%1."}], start_override=4)
    define_list(document, [{"numFmt": "decimal", "lvlText": "%1."}], num=101)
    listed(document, "A")
    listed(document, "B", num=101)
    listed(document, "C")
    text = extracted(document)
    assert "4. A" in text and "1. B" in text and "5. C" in text


@pytest.mark.parametrize(
    "kind,start,expected",
    [
        ("lowerLetter", 26, "z"),
        ("upperLetter", 27, "AA"),
        ("lowerRoman", 4, "iv"),
        ("upperRoman", 14, "XIV"),
        ("decimalZero", 3, "03"),
    ],
)
def test_common_number_formats_are_reconstructed_from_the_definition(
    kind, start, expected
):
    document = Document()
    define_list(document, [{"numFmt": kind, "lvlText": "%1)", "start": start}])
    listed(document, "Nội dung")
    assert expected + ") Nội dung" in extracted(document)


def test_never_restart_level_and_legal_decimal_substitution():
    document = Document()
    define_list(
        document,
        [
            {"numFmt": "upperRoman", "lvlText": "%1."},
            {"numFmt": "lowerLetter", "lvlText": "%1.%2)", "lvlRestart": 0, "isLgl": 1},
        ],
    )
    listed(document, "Nhóm một")
    listed(document, "A", 1)
    listed(document, "Nhóm hai")
    listed(document, "B", 1)
    text = extracted(document)
    assert "I. Nhóm một" in text and "II. Nhóm hai" in text
    assert "1.1) A" in text and "2.2) B" in text


def test_numbering_is_inherited_from_base_style_and_explicit_zero_turns_it_off():
    document = Document()
    define_list(document, [{"numFmt": "decimal", "lvlText": "%1."}])
    base = document.styles.add_style("NumberedBase", WD_STYLE_TYPE.PARAGRAPH)
    child = document.styles.add_style("NumberedChild", WD_STYLE_TYPE.PARAGRAPH)
    child.base_style = base
    props = base.element.get_or_add_pPr()
    num = element("numPr")
    num.append(element("numId", 100))
    props.append(num)
    document.add_paragraph("Inherited", style=child)
    listed(document, "Unnumbered", num=0, style=child)
    text = extracted(document)
    assert (
        "1. Inherited" in text
        and "\nUnnumbered" in text
        and "2. Unnumbered" not in text
    )


def test_bullet_without_office_font_uses_neutral_marker():
    document = Document()
    document.add_paragraph("Điều kiện bắt buộc.", style="List Bullet")
    assert "• Điều kiện bắt buộc." in extracted(document)


@pytest.mark.parametrize(
    "kind",
    ["unknown_format", "missing_num", "bad_level", "style_link", "section_restart"],
)
def test_unknown_numbering_is_rejected_instead_of_guessing_reference_numbers(kind):
    document = Document()
    _, abstract = define_list(
        document,
        [
            {
                "numFmt": "chicago" if kind == "unknown_format" else "decimal",
                "lvlText": "%1.",
            }
        ],
    )
    listed(
        document,
        "Important condition",
        level=9 if kind == "bad_level" else 0,
        num=555 if kind == "missing_num" else 100,
    )
    if kind == "style_link":
        abstract.append(element("numStyleLink", "MissingStyle"))
    elif kind == "section_restart":
        abstract.set(
            "{http://schemas.microsoft.com/office/word/2012/wordml}restartNumberingAfterBreak",
            "1",
        )
    with pytest.raises(DocumentError):
        extracted(document)


@pytest.mark.parametrize("kind", ["footnote", "endnote"])
def test_referenced_note_is_inline_with_its_own_condition_and_unused_notes_are_not_indexed(
    kind,
):
    document = Document()
    paragraph = document.add_paragraph("Hội phí là 2.000.000 đồng")
    reference(paragraph, 7, kind)
    paragraph.add_run(" mỗi năm.")
    data = with_notes(
        document,
        {
            7: "Chỉ áp dụng cho hội viên mới; không hoàn phí sau hạn.",
            8: "UNREFERENCED 99000000",
        },
        kind,
    )
    text = extracted(data=data)
    assert text.index("2.000.000") < text.index("Chỉ áp dụng") < text.index("mỗi năm.")
    assert (
        "không hoàn phí sau hạn" in text
        and "UNREFERENCED" not in text
        and "99000000" not in text
    )


def test_note_reference_inside_table_stays_in_the_correct_data_cell():
    document = Document()
    table = document.add_table(rows=1, cols=2)
    table.cell(0, 0).text = "An Bình"
    paragraph = table.cell(0, 1).paragraphs[0]
    paragraph.text = "2.000.000 đồng"
    reference(paragraph, 7)
    text = extracted(
        data=with_notes(document, {7: "Không áp dụng phí này cho Hòa Phát."})
    )
    assert (
        "Cột A: An Bình | Cột B: 2.000.000 đồng [Chú thích: Không áp dụng phí này cho Hòa Phát.]"
        in text
    )


def test_table_inside_note_retains_its_rows_without_polluting_body_list_counters():
    document = Document()
    paragraph = document.add_paragraph("Mức phí theo nhóm")
    reference(paragraph, 7)
    scratch = Document()
    table = scratch.add_table(rows=2, cols=2)
    for row, values in zip(
        table.rows, [["Doanh nghiệp", "Mức phí"], ["An Bình", "2.000.000 đồng"]]
    ):
        for cell, value in zip(row.cells, values):
            cell.text = value
    text = extracted(data=with_notes(document, {7: table._tbl}))
    assert "Doanh nghiệp: An Bình | Mức phí: 2.000.000 đồng" in text


@pytest.mark.parametrize("kind", ["missing", "external", "cycle", "empty"])
def test_unresolvable_notes_fail_closed_without_partial_indexable_text(kind):
    document = Document()
    paragraph = document.add_paragraph("Hội phí có điều kiện")
    reference(paragraph, 7)
    content = "Chỉ áp dụng cho hội viên mới."
    if kind == "cycle":
        scratch = Document()
        other = scratch.add_paragraph("Loop")
        reference(other, 7)
        content = other._p
    elif kind == "empty":
        content = ""
    data = (
        docx_bytes(document)
        if kind == "missing"
        else with_notes(document, {7: content}, external=kind == "external")
    )
    with pytest.raises(DocumentError):
        extracted(data=data)


def test_hyperlink_visible_text_is_retained_without_fetching_url_or_including_field_instructions():
    document = Document()
    paragraph = document.add_paragraph("Hồ sơ: ")
    link = element("hyperlink")
    run = element("r")
    text = element("t")
    text.text = "Giấy đăng ký doanh nghiệp"
    run.append(text)
    link.append(run)
    paragraph._p.append(link)
    field = element("fldSimple")
    field.set(qn("w:instr"), "DO NOT COPY INSTRUCTIONS")
    run = element("r")
    text = element("t")
    text.text = "; đơn gia nhập"
    run.append(text)
    field.append(run)
    paragraph._p.append(field)
    result = extracted(document)
    assert (
        "Giấy đăng ký doanh nghiệp; đơn gia nhập" in result
        and "INSTRUCTIONS" not in result
    )


def test_repeated_reference_to_one_numbered_note_does_not_renumber_the_note():
    document = Document()
    define_list(document, [{"numFmt": "decimal", "lvlText": "%1."}])
    paragraph = document.add_paragraph("First condition")
    reference(paragraph, 7)
    paragraph = document.add_paragraph("Same condition")
    reference(paragraph, 7)
    scratch = Document()
    note = listed(scratch, "Only new members qualify.")._p
    text = extracted(data=with_notes(document, {7: note}))
    assert text.count("1. Only new members qualify.") == 2
    assert "2. Only new members qualify." not in text


def test_numbered_paragraphs_inside_cells_follow_the_main_document_sequence():
    document = Document()
    define_list(document, [{"numFmt": "decimal", "lvlText": "%1."}])
    listed(document, "Before table")
    table = document.add_table(rows=1, cols=1)
    cell = table.cell(0, 0)
    numbering = element("numPr")
    numbering.append(element("numId", 100))
    cell.paragraphs[0]._p.get_or_add_pPr().append(numbering)
    cell.paragraphs[0].add_run("Inside table")
    listed(document, "After table")
    text = extracted(document)
    assert (
        "1. Before table" in text
        and "2. Inside table" in text
        and "3. After table" in text
    )


def test_explicit_three_level_restart_matches_verified_microsoft_word_output():
    document = Document()
    define_list(
        document,
        [
            {"numFmt": "decimal", "lvlText": "%1."},
            {"numFmt": "decimal", "lvlText": "%1.%2)"},
            {"numFmt": "decimal", "lvlText": "%1.%2.%3)", "lvlRestart": 1},
        ],
    )
    levels = [0, 1, 2, 2, 1, 2, 0, 1, 2]
    expected = [
        "1.",
        "1.1)",
        "1.1.1)",
        "1.1.2)",
        "1.2)",
        "1.2.3)",
        "2.",
        "2.1)",
        "2.1.1)",
    ]
    for index, level in enumerate(levels):
        listed(document, f"Item {index + 1}", level)
    text = extracted(document)
    for index, prefix in enumerate(expected):
        assert f"{prefix} Item {index + 1}" in text


def test_heading_level_uses_the_nearest_matching_style():
    document = Document()
    define_list(
        document,
        [
            {"numFmt": "decimal", "lvlText": "%1.", "pStyle": "ListBase"},
            {"numFmt": "decimal", "lvlText": "%1.%2)", "pStyle": "ListChild"},
        ],
    )
    base = document.styles.add_style("ListBase", WD_STYLE_TYPE.PARAGRAPH)
    child = document.styles.add_style("ListChild", WD_STYLE_TYPE.PARAGRAPH)
    child.base_style = base
    num = element("numPr")
    num.append(element("numId", 100))
    base.element.get_or_add_pPr().append(num)
    document.add_paragraph("Child heading", style=child)
    assert "1.1) Child heading" in extracted(document)


@pytest.mark.parametrize("position", ["inline", "block"])
def test_unresolved_tracked_changes_are_rejected_instead_of_silently_dropping_conditions(
    position,
):
    document = Document()
    paragraph = document.add_paragraph("Fee policy.")
    change = element("ins")
    if position == "inline":
        run = element("r")
        text = element("t")
        text.text = "Only first term"
        run.append(text)
        change.append(run)
        paragraph._p.append(change)
    else:
        other = document.add_paragraph("Only first term")
        other._p.getparent().remove(other._p)
        change.append(other._p)
        document.element.body.insert(1, change)
    with pytest.raises(DocumentError) as error:
        extracted(document)
    assert error.value.code == "AI_DOCUMENT_UNSUPPORTED_STRUCTURE"
