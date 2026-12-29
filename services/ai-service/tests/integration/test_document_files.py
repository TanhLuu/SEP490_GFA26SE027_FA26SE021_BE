"""File -> actual extraction -> embeddings -> SQL retrieval -> verified answer.

Only model HTTP is stubbed; no fixtures are pre-ingested as extracted text.
"""

from pathlib import Path
from uuid import uuid4

import pytest
from docx import Document

from tests.documents.files import docx_bytes, table_file, marked
from tests.integration.conftest import ANSWER
from tests.integration.file_pipeline import upload, stored
from tests.documents.word_structure import define_list, listed, reference


pytestmark = [pytest.mark.integration, pytest.mark.mf05]
MIME = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
DOC = Path(__file__).parents[1] / "fixtures/documents/membership-policy.doc"


@pytest.mark.parametrize("kind", ["txt", "doc", "docx"])
async def test_actual_file_upload_indexes_and_answers_with_original_document_citation(
    ai_host, kind
):
    tenant = await ai_host.tenant()
    if kind == "doc":
        data = DOC.read_bytes()
        mime = "application/msword"
        quote = "Hội phí gia nhập lần đầu là 2.000.000 đồng cho một năm."
    else:
        quote = "The annual membership fee is 2000000 VND." if kind == "txt" else ANSWER
        mime = "text/plain"
        data = quote.encode("utf-8-sig")
        if kind == "docx":
            document = Document()
            document.add_paragraph(quote)
            data = docx_bytes(document)
            mime = MIME
    response, identity = await upload(ai_host, tenant, data, "policy." + kind, mime)
    assert response.status_code == 200, response.text
    result = response.json()
    assert result["detected_file_type"] == kind.upper() and result["page_count"] >= 1
    text, counts = await stored(ai_host, tenant, result["document_id"])
    assert quote in text and counts[0] == 1 and counts[1] == counts[2] > 0
    answer = ANSWER if kind == "txt" else quote
    ai_host.models.answer_outputs = [{"sections": [{"text": answer, "sources": [1]}]}] * 2
    ai_host.models.review_outputs = [
        {"verdict": "SUPPORTED", "passages": [{"source": 1, "quote": quote}]}
    ]
    response = await ai_host.client.post(
        "/internal/ai/assistant/answer",
        headers=ai_host.headers(tenant),
        json={
            "tenant_id": str(tenant),
            "user_message": "Hội phí gia nhập lần đầu là bao nhiêu?"
            if kind == "doc"
            else "Hội phí hằng năm là bao nhiêu?",
            "retrieval_query": "Hội phí gia nhập lần đầu là bao nhiêu?"
            if kind == "doc"
            else "Hội phí hằng năm là bao nhiêu?",
            "source_types": ["ASSOCIATION_DOCUMENT"],
            "association_document_ids": [identity],
        },
    )
    assert response.status_code == 200, response.text
    body = response.json()
    assert answer in body["content"] and not body["no_evidence"]
    assert {row["external_document_id"] for row in body["citations"]} == {identity}
    assert quote in body["citations"][0]["excerpt"]


async def test_multirow_table_upload_retains_company_year_and_price_together_in_stored_chunks(
    ai_host,
):
    tenant = await ai_host.tenant()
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
    response, _ = await upload(ai_host, tenant, docx_bytes(document), "fees.docx", MIME)
    assert response.status_code == 200, response.text
    text, counts = await stored(ai_host, tenant)
    assert counts[1] == counts[2] > 0
    assert (
        "Doanh nghiệp: An Bình | Hội phí / 2025: 2.000.000 đồng | Hội phí / 2026: 3.000.000 đồng"
        in text
    )
    assert (
        "Doanh nghiệp: Hòa Phát | Hội phí / 2025: 4.000.000 đồng | Hội phí / 2026: 5.000.000 đồng"
        in text
    )


async def test_upload_retries_do_not_duplicate_chunks_and_new_version_supersedes_old(
    ai_host,
):
    tenant = await ai_host.tenant()
    first, identity = await upload(ai_host, tenant, ANSWER.encode())
    second, _ = await upload(ai_host, tenant, ANSWER.encode(), external_id=identity)
    assert first.status_code == second.status_code == 200
    assert first.json()["document_id"] == second.json()["document_id"]
    _, counts = await stored(ai_host, tenant)
    assert counts == (1, 1, 1)
    changed, _ = await upload(
        ai_host,
        tenant,
        b"The annual membership fee is 3000000 VND.",
        external_id=identity,
        version="2",
    )
    assert changed.status_code == 200, changed.text
    ai_host.models.answer_outputs = [{"sections": [
        {"text": "Hội phí hằng năm là 3000000 VND.", "sources": [1]}
    ]}] * 2
    response = await ai_host.ask(tenant, [identity])
    assert response.status_code == 200, response.text
    assert response.json()["citations"][0]["source_version"] == "2"
    assert "2000000" not in response.json()["content"]
    assert "3000000" in response.json()["content"]


@pytest.mark.parametrize(
    "failure,status,code",
    [
        ("wrong_tenant", 403, "AI_AUTH_CALLER_FORBIDDEN"),
        ("wrong_source", 403, "AI_AUTH_CALLER_FORBIDDEN"),
        ("wrong_writer", 403, "AI_AUTH_CALLER_FORBIDDEN"),
        ("pdf", 415, "AI_DOCUMENT_UNSUPPORTED_TYPE"),
        ("mime", 415, "AI_DOCUMENT_UNSUPPORTED_TYPE"),
        ("renamed_docx", 422, "AI_DOCUMENT_INVALID_FILE"),
        ("corrupt_doc", 422, "AI_DOCUMENT_INVALID_FILE"),
        ("empty", 422, "AI_DOCUMENT_TEXT_NOT_FOUND"),
        ("pages", 413, "AI_DOCUMENT_TOO_MANY_PAGES"),
        ("bytes", 413, "AI_DOCUMENT_FILE_TOO_LARGE"),
        ("unknown_field", 400, "AI_DOCUMENT_INVALID_FILE"),
        ("encoding", 422, "AI_DOCUMENT_INVALID_ENCODING"),
        ("missing_note", 422, "AI_DOCUMENT_INVALID_FILE"),
        ("unknown_numbering", 422, "AI_DOCUMENT_UNSUPPORTED_STRUCTURE"),
    ],
)
async def test_rejected_uploads_never_write_context_or_call_models(
    ai_host, failure, status, code
):
    tenant = await ai_host.tenant()
    metadata = {}
    headers = None
    data = ANSWER.encode()
    name = "policy.txt"
    mime = "text/plain"
    if failure == "wrong_tenant":
        metadata["tenant_id"] = str(uuid4())
    elif failure == "wrong_source":
        metadata["external_source_id"] = str(uuid4())
    elif failure == "wrong_writer":
        headers = ai_host.headers(tenant, subject="platform-tenant-service")
    elif failure == "pdf":
        name = "policy.pdf"
        mime = "application/pdf"
        data = b"%PDF-1.7"
    elif failure == "mime":
        mime = "application/msword"
    elif failure == "renamed_docx":
        name = "policy.docx"
        mime = MIME
    elif failure == "corrupt_doc":
        name = "policy.doc"
        mime = "application/msword"
    elif failure == "empty":
        data = b" \n"
    elif failure == "pages":
        data = b"x" * (
            ai_host.settings.document_chars_per_page
            * (ai_host.settings.association_document_max_pages + 1)
        )
    elif failure == "bytes":
        data = b"x" * (ai_host.settings.document_upload_max_bytes + 1)
    elif failure == "unknown_field":
        metadata["unexpected"] = "no"
    elif failure == "encoding":
        data = "Xin chào".encode("utf-16")
    elif failure in {"missing_note", "unknown_numbering"}:
        document = Document()
        name = "policy.docx"
        mime = MIME
        if failure == "missing_note":
            reference(document.add_paragraph("Condition"), 7)
        else:
            define_list(document, [{"numFmt": "chicago", "lvlText": "%1."}])
            listed(document, "Important condition")
        data = docx_bytes(document)
    response, _ = await upload(
        ai_host, tenant, data, name, mime, headers=headers, metadata=metadata
    )
    assert response.status_code == status, response.text
    assert response.json()["code"] == code, response.text
    assert (await stored(ai_host, tenant))[1] == (0, 0, 0)
    assert not ai_host.models.calls


async def test_docx_limit_counts_file_bytes_without_multipart_headers(ai_host):
    from io import BytesIO
    from zipfile import ZipFile, ZIP_STORED

    tenant = await ai_host.tenant()
    document = Document()
    document.add_paragraph(ANSWER)
    data = docx_bytes(document)
    limit = 10 * 1024 * 1024

    def padded(size):
        stream = BytesIO(data)
        with ZipFile(stream, "a") as archive:
            archive.writestr("word/media/photo.bin", bytes(size), ZIP_STORED)
        return stream.getvalue()

    remaining = limit - len(padded(0))
    for extra in (0, 1):
        payload = padded(remaining + extra)
        assert len(payload) == limit + extra
        response, _ = await upload(ai_host, tenant, payload, "full.docx", MIME)
        assert response.status_code == (413 if extra else 200), response.text
