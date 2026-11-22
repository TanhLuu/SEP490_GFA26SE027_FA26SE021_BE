from dataclasses import replace
from pathlib import PurePath
from zipfile import BadZipFile

from docx.opc.exceptions import PackageNotFoundError
from pypdf.errors import PyPdfError

from app.core.config import Settings
from app.documents.extractors import extract_txt, extract_pdf, extract_docx
from app.documents.legacy_doc import extract_doc
from app.documents.models import DocumentError, ExtractedDocument
from app.features.knowledge.context_chunker import normalize_content

_PARSERS = {".doc": ("DOC", extract_doc, "application/msword"),
            ".txt": ("TXT", extract_txt, "text/plain"),
            ".pdf": ("PDF", extract_pdf, "application/pdf"),
            ".docx": ("DOCX", extract_docx, "application/vnd.openxmlformats-officedocument.wordprocessingml.document")}


def validate_filename_type(filename: str | None, content_type: str | None):
    if (not filename or not filename.strip() or len(filename) > 255 or filename in {".", ".."}
            or any(c in filename for c in "/\\:") or any(ord(c) < 32 or ord(c) == 127 for c in filename)):
        raise DocumentError("AI_DOCUMENT_INVALID_FILE", 400)
    extension = PurePath(filename).suffix.lower()
    if extension not in _PARSERS:
        raise DocumentError("AI_DOCUMENT_UNSUPPORTED_TYPE", 415)
    kind, parser, mime = _PARSERS[extension]
    declared = (content_type or "").split(";", 1)[0].strip().lower()
    # Generic binary MIME is common for curl file upload; signature/structural
    # parsing is still mandatory. A contradictory specific MIME is rejected.
    if declared not in {mime, "application/octet-stream", ""}:
        raise DocumentError("AI_DOCUMENT_UNSUPPORTED_TYPE", 415)
    return kind, parser


def extract_document(data: bytes, filename: str | None, content_type: str | None, settings: Settings) -> ExtractedDocument:
    if len(data) > settings.document_upload_max_bytes:
        raise DocumentError("AI_DOCUMENT_FILE_TOO_LARGE", 413)
    kind, parser = validate_filename_type(filename, content_type)
    try:
        text, pages = parser(data, settings)
    except DocumentError:
        raise
    except (UnicodeError, ValueError, OSError, KeyError, IndexError, BadZipFile, PyPdfError, PackageNotFoundError):
        raise DocumentError("AI_DOCUMENT_INVALID_FILE") from None
    except Exception:
        raise DocumentError("AI_DOCUMENT_EXTRACTION_FAILED") from None
    if not text.strip():
        raise DocumentError("AI_DOCUMENT_TEXT_NOT_FOUND")
    normalized = normalize_content(text, settings)  # Same secret/length/normalization policy as JSON.
    return ExtractedDocument(kind, filename, normalized, len(normalized), pages)


def require_association_type(filename: str | None) -> None:
    """Association knowledge supports TXT, DOC and DOCX only."""
    if PurePath(filename or "").suffix.lower() not in {".txt", ".doc", ".docx"}:
        raise DocumentError("AI_DOCUMENT_UNSUPPORTED_TYPE", 415)


def estimated_pages(document: ExtractedDocument, settings: Settings, declared: int | None = None) -> int:
    """Formats without fixed pages count one page per `document_chars_per_page` characters; a larger page
    count declared by the file itself (DOCX metadata, PDF pages) wins."""
    by_length = -(-document.extracted_character_count // settings.document_chars_per_page)
    return max(by_length, document.page_count or 0, declared or 0, 1)


def enforce_association_pages(document: ExtractedDocument, settings: Settings,
                              declared: int | None = None) -> ExtractedDocument:
    pages = estimated_pages(document, settings, declared)
    if pages > settings.association_document_max_pages:
        raise DocumentError("AI_DOCUMENT_TOO_MANY_PAGES", 413)
    return replace(document, page_count=pages)


def association_extraction_settings(settings: Settings) -> Settings:
    # Scope the larger extraction budget to association uploads; other JSON/owner projections keep their own limit.
    return settings.model_copy(update={"context_max_document_chars": min(1000000,
        max(settings.context_max_document_chars, settings.association_document_max_pages * settings.document_chars_per_page + settings.document_chars_per_page))})
