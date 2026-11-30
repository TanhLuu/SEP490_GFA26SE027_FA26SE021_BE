"""Actual file bytes and parser budgets; no app database or external AI calls."""

from pathlib import Path
from io import BytesIO
from zipfile import ZipFile, ZIP_DEFLATED

import pytest
from docx import Document

from app.core.config import Settings
from app.documents.models import DocumentError
from app.documents.service import extract_document, enforce_association_pages
from tests.documents.files import docx_bytes


DOC = Path(__file__).parents[1] / "fixtures/documents/membership-policy.doc"
MIME = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"


def settings(**changes):
    return Settings(_env_file=None, AI_ENVIRONMENT="Test").model_copy(update=changes)


@pytest.mark.parametrize("bom", [False, True])
def test_real_utf8_txt_preserves_vietnamese_and_normalizes_line_endings(bom):
    text = "Hội phí gia hạn là 1.200.000 đồng.\r\nKhông hoàn phí sau hạn."
    data = text.encode("utf-8-sig" if bom else "utf-8")
    result = extract_document(
        data, "QUY-CHE.TXT", "text/plain; charset=utf-8", settings()
    )
    assert (
        result.text == text.replace("\r\n", "\n") and result.detected_file_type == "TXT"
    )


def test_genuine_binary_doc_is_parsed_passively_with_vietnamese_numbers_dates_and_roles_intact():
    data = DOC.read_bytes()
    assert data.startswith(bytes.fromhex("d0cf11e0a1b11ae1"))
    result = extract_document(data, "policy.doc", "application/msword", settings())
    for value in (
        "2.000.000",
        "1.200.000",
        "20/12/2026",
        "Nguyễn Thị Lan",
        "Trần Văn Minh",
    ):
        assert value in result.text
    assert result.detected_file_type == "DOC"


@pytest.mark.parametrize(
    "data,name,mime",
    [
        ("Xin chào".encode("utf-16"), "policy.txt", "text/plain"),
        (b"\x80\x81", "policy.txt", "text/plain"),
        (b"hello\x00world", "policy.txt", "text/plain"),
        (b"hello", "policy.doc", "application/msword"),
        (b"hello", "policy.docx", MIME),
        (b"", "policy.txt", "text/plain"),
        (b" \n\t", "policy.txt", "text/plain"),
        (b"hello", "../policy.txt", "text/plain"),
        (b"hello", "policy.txt", "application/msword"),
    ],
)
def test_invalid_bytes_empty_files_unsafe_names_and_contradictory_mime_are_rejected(
    data, name, mime
):
    with pytest.raises(DocumentError):
        extract_document(data, name, mime, settings())


def test_byte_and_character_limits_are_enforced_without_returning_partial_text():
    with pytest.raises(DocumentError) as error:
        extract_document(
            b"hello world",
            "policy.txt",
            "text/plain",
            settings(document_upload_max_bytes=5),
        )
    assert (
        error.value.code == "AI_DOCUMENT_FILE_TOO_LARGE" and error.value.status == 413
    )
    document = Document()
    document.add_paragraph("x" * 300)
    with pytest.raises(DocumentError) as error:
        extract_document(
            docx_bytes(document),
            "policy.docx",
            MIME,
            settings(context_max_document_chars=100),
        )
    assert error.value.code == "AI_CONTEXT_DOCUMENT_TOO_LARGE"


def test_declared_and_estimated_page_limits_cannot_be_bypassed():
    result = extract_document(b"hello world", "policy.txt", "text/plain", settings())
    with pytest.raises(DocumentError):
        enforce_association_pages(
            result, settings(association_document_max_pages=1), declared=2
        )
    with pytest.raises(DocumentError):
        enforce_association_pages(
            result,
            settings(association_document_max_pages=1, document_chars_per_page=5),
        )


@pytest.mark.parametrize("unsafe", ["traversal", "entity", "macro", "expanded"])
def test_unsafe_docx_container_is_rejected_before_content_is_used(unsafe):
    document = Document()
    document.add_paragraph("Safe synthetic text.")
    original = docx_bytes(document)
    out = BytesIO()
    with (
        ZipFile(BytesIO(original)) as source,
        ZipFile(out, "w", ZIP_DEFLATED) as target,
    ):
        for info in source.infolist():
            data = source.read(info)
            if unsafe == "entity" and info.filename == "word/document.xml":
                data = b'<!DOCTYPE a [<!ENTITY e "unsafe">]>' + data
            target.writestr(info.filename, data)
        if unsafe == "traversal":
            target.writestr("../outside.txt", b"unsafe")
        if unsafe == "macro":
            target.writestr("word/vbaProject.bin", b"unsafe")
        if unsafe == "expanded":
            target.writestr("word/oversized.xml", b"x" * 200000)
    with pytest.raises(DocumentError) as error:
        extract_document(out.getvalue(), "policy.docx", MIME, settings())
    assert error.value.code == "AI_DOCUMENT_ARCHIVE_UNSAFE"
