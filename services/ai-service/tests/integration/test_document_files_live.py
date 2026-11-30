"""Actual TXT/DOC/DOCX uploads and local Ollama; isolated PostgreSQL only."""

from pathlib import Path

import pytest
from docx import Document

from tests.documents.files import docx_bytes, table_file, marked
from tests.integration.file_pipeline import upload, stored
from tests.integration.test_assistant_live import (
    live_host as live_host,
    normalized,
    MODEL,
)
from tests.integration.test_assistant_multi_live import ask
from tests.documents.word_structure import reference, with_notes


pytestmark = [
    pytest.mark.integration,
    pytest.mark.skipif(not MODEL, reason="Opt-in local Ollama evaluation"),
]
MIME = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
DOC = Path(__file__).parents[1] / "fixtures/documents/membership-policy.doc"


async def uploaded(host, tenant, data, name, mime, title):
    response, identity = await upload(host, tenant, data, name, mime, title=title)
    assert response.status_code == 200, response.text
    text, counts = await stored(host, tenant, response.json()["document_id"])
    assert text and counts[1] == counts[2] > 0
    return identity, text


async def test_live_txt_bom_refund_cutoff_is_preserved_through_actual_upload(live_host):
    tenant = await live_host.tenant()
    content = (
        "Phí tham dự sự kiện là 350.000 đồng mỗi người.\n"
        "Chỉ hoàn phí nếu gửi yêu cầu hủy trước ngày 20/12/2026.\n"
        "Hủy từ ngày 20/12/2026 trở đi không được hoàn phí."
    )
    identity, _ = await uploaded(
        live_host,
        tenant,
        content.encode("utf-8-sig"),
        "refund.txt",
        "text/plain",
        "Chính sách hoàn phí",
    )
    body = await ask(
        live_host,
        tenant,
        [identity],
        [identity],
        "Hủy đúng ngày 20/12/2026 có được hoàn phí không?",
    )
    text = normalized(body["content"])
    assert "không" in text and "20/12/2026" in text, text
    assert body["citations"] and not body["no_evidence"]


async def test_live_genuine_binary_doc_distinguishes_program_lead_from_finance_lead(
    live_host,
):
    tenant = await live_host.tenant()
    identity, _ = await uploaded(
        live_host,
        tenant,
        DOC.read_bytes(),
        "policy.doc",
        "application/msword",
        "Quy định hội viên Hòa Bình",
    )
    body = await ask(
        live_host,
        tenant,
        [identity],
        [identity],
        "Ai phụ trách chương trình Cầu nối xanh?",
    )
    text = normalized(body["content"])
    assert "nguyễn thị lan" in text and "trần văn minh" not in text, text
    assert {row["external_document_id"] for row in body["citations"]} == {identity}


async def test_live_multilevel_docx_table_keeps_company_year_and_price_bound(live_host):
    tenant = await live_host.tenant()
    document, table = table_file(
        [
            ["Doanh nghiệp", "Hội phí", ""],
            ["", "", ""],
            ["An Bình", "2.000.000 đồng", "3.000.000 đồng"],
            ["Hòa Phát", "4.000.000 đồng", "5.000.000 đồng"],
        ]
    )
    table.cell(0, 1).merge(table.cell(0, 2)).text = "Hội phí"
    table.cell(0, 0).merge(table.cell(1, 0)).text = "Doanh nghiệp"
    table.cell(1, 1).text = "2025"
    table.cell(1, 2).text = "2026"
    marked(table.rows[0])
    marked(table.rows[1])
    identity, text = await uploaded(
        live_host,
        tenant,
        docx_bytes(document),
        "fees.docx",
        MIME,
        "Hội phí theo doanh nghiệp và năm",
    )
    assert (
        "Doanh nghiệp: An Bình | Hội phí / 2025: 2.000.000 đồng | Hội phí / 2026: 3.000.000 đồng"
        in text
    )
    body = await ask(
        live_host,
        tenant,
        [identity],
        [identity],
        "Doanh nghiệp An Bình đóng hội phí năm 2026 bao nhiêu?",
    )
    answer = normalized(body["content"])
    assert "an bình" in answer and "3000000" in answer, answer
    assert "5000000" not in answer, answer
    assert body["citations"] and not body["no_evidence"]


async def test_live_headerless_docx_table_does_not_lose_first_company(live_host):
    tenant = await live_host.tenant()
    document, _ = table_file(
        [["Công ty An Bình", "2.000.000 đồng"], ["Công ty Hòa Phát", "3.000.000 đồng"]]
    )
    identity, text = await uploaded(
        live_host,
        tenant,
        docx_bytes(document),
        "fees.docx",
        MIME,
        "Hội phí doanh nghiệp năm 2026",
    )
    assert "Cột A: Công ty An Bình | Cột B: 2.000.000 đồng" in text
    body = await ask(
        live_host,
        tenant,
        [identity],
        [identity],
        "Công ty An Bình đóng hội phí năm 2026 bao nhiêu?",
    )
    answer = normalized(body["content"])
    assert "2000000" in answer and "3000000" not in answer, answer
    assert body["citations"] and not body["no_evidence"]


async def test_live_docx_table_near_end_of_long_file_remains_searchable(live_host):
    tenant = await live_host.tenant()
    document = Document()
    noise = (
        "Bộ phận văn thư tổ chức lưu trữ biên bản và kiểm tra danh mục hồ sơ định kỳ. "
        "Nhân sự cập nhật sổ theo dõi và chuyển thông tin đến đơn vị phụ trách. "
        "Công tác tổ chức bảo đảm sự phối hợp giữa các đơn vị theo quy trình đã ban hành."
    )
    for number in range(1, 81):
        document.add_paragraph(f"Điều {number}. Quy trình vận hành")
        if number != 79:
            document.add_paragraph(noise)
        else:
            table = document.add_table(rows=3, cols=3)
            for row, values in zip(
                table.rows,
                [
                    ["Doanh nghiệp", "Hội phí", "Năm"],
                    ["An Bình", "7.000.000 đồng", "2026"],
                    ["Hòa Phát", "9.000.000 đồng", "2026"],
                ],
            ):
                for cell, value in zip(row.cells, values):
                    cell.text = value
            marked(table.rows[0])
    identity, _ = await uploaded(
        live_host,
        tenant,
        docx_bytes(document),
        "long.docx",
        MIME,
        "Quy chế và hội phí doanh nghiệp",
    )
    assert (await stored(live_host, tenant))[1][1] >= 75
    body = await ask(
        live_host,
        tenant,
        [identity],
        [identity],
        "Hội phí của doanh nghiệp An Bình năm 2026 là bao nhiêu?",
    )
    answer = normalized(body["content"])
    assert "7000000" in answer and "9000000" not in answer, answer
    assert body["citations"] and not body["no_evidence"]


async def test_live_mixed_uploaded_formats_join_rules_without_losing_sources(live_host):
    tenant = await live_host.tenant()
    txt = "Hồ sơ xin gia nhập phải có giấy chứng nhận đăng ký doanh nghiệp và đơn gia nhập."
    a, _ = await uploaded(
        live_host,
        tenant,
        txt.encode(),
        "application.txt",
        "text/plain",
        "Hồ sơ gia nhập",
    )
    b, _ = await uploaded(
        live_host,
        tenant,
        DOC.read_bytes(),
        "fees.doc",
        "application/msword",
        "Hội phí gia nhập",
    )
    document = Document()
    document.add_paragraph(
        "Tư cách hội viên chỉ có hiệu lực sau khi hồ sơ được duyệt và hội phí đã thanh toán thành công."
    )
    c, _ = await uploaded(
        live_host,
        tenant,
        docx_bytes(document),
        "activation.docx",
        MIME,
        "Hiệu lực hội viên",
    )
    ids = [a, b, c]
    body = await ask(
        live_host,
        tenant,
        ids,
        ids,
        "Tổng hợp từ tất cả tài liệu đã chọn: hồ sơ gia nhập cần giấy tờ gì, hội phí lần đầu bao nhiêu và khi nào hội viên có hiệu lực?",
    )
    answer = normalized(body["content"])
    for value in (
        "đăng ký doanh nghiệp",
        "đơn gia nhập",
        "2000000",
        "được duyệt",
        "thanh toán",
    ):
        assert value in answer, answer
    assert {row["external_document_id"] for row in body["citations"]} == set(ids)


async def test_live_uploaded_table_does_not_invent_an_unknown_company_fee(live_host):
    tenant = await live_host.tenant()
    document, _ = table_file(
        [
            ["Doanh nghiệp", "Mức phí"],
            ["An Bình", "2.000.000 đồng"],
            ["Hòa Phát", "3.000.000 đồng"],
        ],
        True,
    )
    identity, _ = await uploaded(
        live_host,
        tenant,
        docx_bytes(document),
        "fees.docx",
        MIME,
        "Hội phí doanh nghiệp năm 2026",
    )
    body = await ask(
        live_host,
        tenant,
        [identity],
        [identity],
        "Công ty Minh Long đóng hội phí năm 2026 bao nhiêu?",
    )
    assert body["no_evidence"] and not body["citations"], body["content"]


async def test_live_automatic_numbered_step_can_be_queried_by_its_number(live_host):
    tenant = await live_host.tenant()
    document = Document()
    document.add_paragraph(
        "Nộp giấy chứng nhận đăng ký doanh nghiệp và đơn gia nhập.", style="List Number"
    )
    document.add_paragraph(
        "Thanh toán hội phí gia nhập lần đầu 2.000.000 đồng.", style="List Number"
    )
    document.add_paragraph("Chờ xác nhận tư cách hội viên.", style="List Number")
    identity, text = await uploaded(
        live_host, tenant, docx_bytes(document), "steps.docx", MIME, "Các bước gia nhập"
    )
    assert "2. Thanh toán hội phí gia nhập lần đầu 2.000.000 đồng." in text
    body = await ask(
        live_host,
        tenant,
        [identity],
        [identity],
        "Bước 2 của quy trình gia nhập yêu cầu làm gì và bao nhiêu tiền?",
    )
    answer = normalized(body["content"])
    assert "2000000" in answer and "thanh toán" in answer, answer
    assert body["citations"] and not body["no_evidence"]


async def test_live_refund_qualification_in_footnote_is_not_lost(live_host):
    tenant = await live_host.tenant()
    document = Document()
    paragraph = document.add_paragraph("Hội viên được hoàn phí khi hủy đăng ký")
    reference(paragraph, 7)
    paragraph.add_run(".")
    data = with_notes(
        document,
        {
            7: "Chỉ hoàn phí nếu gửi yêu cầu hủy trước ngày 20/12/2026. Hủy từ ngày 20/12/2026 trở đi không được hoàn phí."
        },
    )
    identity, text = await uploaded(
        live_host, tenant, data, "refund.docx", MIME, "Quy định hoàn phí và chú thích"
    )
    assert "[Chú thích:" in text and "không được hoàn phí" in text
    body = await ask(
        live_host,
        tenant,
        [identity],
        [identity],
        "Hủy đúng ngày 20/12/2026 có được hoàn phí không?",
    )
    answer = normalized(body["content"])
    assert "không" in answer and "20/12/2026" in answer, answer
    assert body["citations"] and not body["no_evidence"]
