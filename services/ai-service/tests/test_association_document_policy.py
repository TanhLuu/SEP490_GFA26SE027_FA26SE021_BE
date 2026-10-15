from io import BytesIO
from zipfile import ZipFile, ZIP_DEFLATED

import pytest
from docx import Document

from app.core.config import Settings
from app.documents.extractors import docx_declared_pages
from app.documents.models import DocumentError, ExtractedDocument
from app.documents.service import enforce_association_pages, require_association_type


def settings(**changes):
    return Settings(**{"AI_ASSOCIATION_DOCUMENT_MAX_PAGES": 15, "AI_DOCUMENT_CHARS_PER_PAGE": 3000, **changes})


def doc(chars, declared=None):
    return ExtractedDocument("TXT", "a.txt", "x" * chars, chars, declared)


@pytest.mark.parametrize("name", ["quy-che.txt", "DIEU-LE.DOCX"])
def test_txt_and_docx_are_accepted(name):
    require_association_type(name)


@pytest.mark.parametrize("name", ["dieu-le.pdf", "anh.png", "noext", None])
def test_other_types_are_refused_for_association_documents(name):
    with pytest.raises(DocumentError) as error:
        require_association_type(name)
    assert (error.value.code, error.value.status) == ("AI_DOCUMENT_UNSUPPORTED_TYPE", 415)


def test_page_budget_uses_length_estimate_or_a_larger_declared_count():
    assert enforce_association_pages(doc(1), settings()).page_count == 1
    assert enforce_association_pages(doc(45000), settings()).page_count == 15
    with pytest.raises(DocumentError) as error:
        enforce_association_pages(doc(45001), settings())
    assert (error.value.code, error.value.status) == ("AI_DOCUMENT_TOO_MANY_PAGES", 413)
    with pytest.raises(DocumentError):
        enforce_association_pages(doc(100), settings(), 16)
    assert enforce_association_pages(doc(100), settings(AI_ASSOCIATION_DOCUMENT_MAX_PAGES=20), 16).page_count == 16


def test_docx_declared_pages_are_read_from_word_metadata():
    buffer = BytesIO()
    Document().save(buffer)
    source = ZipFile(BytesIO(buffer.getvalue()))
    rebuilt = BytesIO()
    with ZipFile(rebuilt, "w", ZIP_DEFLATED) as target:
        for item in source.infolist():
            content = source.read(item.filename)
            if item.filename == "docProps/app.xml":
                content = b'<?xml version="1.0"?><Properties xmlns="http://schemas.openxmlformats.org/officeDocument/2006/extended-properties"><Pages>17</Pages></Properties>'
            target.writestr(item.filename, content)
    assert docx_declared_pages(rebuilt.getvalue()) == 17
    without = BytesIO()
    with ZipFile(without, "w", ZIP_DEFLATED) as target:
        for item in source.infolist():
            if item.filename != "docProps/app.xml":
                target.writestr(item.filename, source.read(item.filename))
    assert docx_declared_pages(without.getvalue()) is None
