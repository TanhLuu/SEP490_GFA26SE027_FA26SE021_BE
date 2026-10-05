from pathlib import PurePath
from zipfile import BadZipFile

from docx.opc.exceptions import PackageNotFoundError
from pypdf.errors import PyPdfError

from app.core.config import Settings
from app.documents.extractors import extract_txt, extract_pdf, extract_docx
from app.documents.models import DocumentError, ExtractedDocument
from app.services.context_chunker import normalize_content

_PARSERS = {".txt": ("TXT", extract_txt, "text/plain"),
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
