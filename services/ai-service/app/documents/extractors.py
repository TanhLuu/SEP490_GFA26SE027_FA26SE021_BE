"""Parsers never execute content, fetch URLs or extract archives to paths."""
from io import BytesIO
import logging
import re
from pathlib import PurePosixPath
import stat
from zipfile import ZipFile, ZIP_DEFLATED, ZIP_STORED

from docx import Document
from docx.table import Table
from docx.text.paragraph import Paragraph
from docx.oxml.ns import qn
from pypdf import PdfReader

from app.core.config import Settings
from app.documents.models import DocumentError
from app.documents.docx_tables import table_lines
from app.documents.docx_numbering import Numbering
from app.documents.docx_notes import Notes

# Parser diagnostics can quote untrusted document metadata. Suppress them,
# rather than log raw parser warnings/exceptions through the hosting root.
logging.getLogger("pypdf").addHandler(logging.NullHandler())
logging.getLogger("pypdf").propagate = False


def bounded_parts(parts, max_chars: int) -> str:
    result, total = [], 0
    for part in parts:
        total += len(part) + (1 if result else 0)
        if total > max_chars:
            raise DocumentError("AI_CONTEXT_DOCUMENT_TOO_LARGE", 413)
        result.append(part)
    return "\n".join(result)


def extract_txt(data: bytes, settings: Settings) -> tuple[str, None]:
    try:
        text = data.decode("utf-8-sig", errors="strict")
    except UnicodeDecodeError:
        raise DocumentError("AI_DOCUMENT_INVALID_ENCODING", 422) from None
    # Only UTF-8 is supported; do not guess legacy or UTF-16 encodings.
    if any((ord(c) < 32 and c not in "\t\n\r") or ord(c) == 127 for c in text):
        raise DocumentError("AI_DOCUMENT_INVALID_FILE")
    return text, None


def extract_pdf(data: bytes, settings: Settings) -> tuple[str, int]:
    if not data.startswith(b"%PDF-"):
        raise DocumentError("AI_DOCUMENT_INVALID_FILE")
    reader = PdfReader(BytesIO(data), strict=True)
    if reader.is_encrypted:
        raise DocumentError("AI_DOCUMENT_INVALID_FILE")
    count = len(reader.pages)
    if count > settings.document_pdf_max_pages:
        raise DocumentError("AI_DOCUMENT_TOO_MANY_PAGES", 413)
    if count == 0:
        raise DocumentError("AI_DOCUMENT_INVALID_FILE")
    def pages():
        expanded = 0
        for page in reader.pages:
            # An additional finite decoded stream budget; pypdf also bounds
            # decompression. This is not a process-level CPU/memory sandbox.
            contents = page.get_contents()
            if contents is not None:
                expanded += len(contents.get_data())
                if expanded > 52428800:
                    raise DocumentError("AI_DOCUMENT_FILE_TOO_LARGE", 413)
            yield page.extract_text() or ""
    return bounded_parts(pages(), settings.context_max_document_chars), count


def validate_docx_archive(data: bytes, settings: Settings) -> None:
    if not data.startswith(b"PK\x03\x04"):
        raise DocumentError("AI_DOCUMENT_INVALID_FILE")
    with ZipFile(BytesIO(data)) as archive:
        entries = archive.infolist()
        if len(entries) > settings.document_docx_max_entries:
            raise DocumentError("AI_DOCUMENT_ARCHIVE_UNSAFE")
        total, names, actual = 0, set(), 0
        for entry in entries:
            name = entry.orig_filename
            path = PurePosixPath(name)
            if (not name or name != entry.filename or name in names or path.is_absolute() or "\\" in name or ":" in name
                    or any(p in {"", ".", ".."} for p in name.rstrip("/").split("/"))
                    or any(ord(c) < 32 or ord(c) == 127 for c in name)
                    or len(name) > 512 or stat.S_ISLNK(entry.external_attr >> 16)
                    or entry.flag_bits & 1 or entry.compress_type not in {ZIP_STORED, ZIP_DEFLATED}):
                raise DocumentError("AI_DOCUMENT_ARCHIVE_UNSAFE")
            names.add(name)
            total += entry.file_size
            if (total > settings.document_docx_max_uncompressed_bytes
                    or entry.file_size / max(1, entry.compress_size) > settings.document_docx_max_compression_ratio):
                raise DocumentError("AI_DOCUMENT_ARCHIVE_UNSAFE")
            if "vbaproject" in name.lower() or name.lower().startswith("word/embeddings/"):
                raise DocumentError("AI_DOCUMENT_ARCHIVE_UNSAFE")
            # Read bounded pieces to verify real expansion/CRC, not just trust
            # central directory claims. No ZIP member is written to disk.
            with archive.open(entry) as member:
                while chunk := member.read(65536):
                    actual += len(chunk)
                    if actual > settings.document_docx_max_uncompressed_bytes:
                        raise DocumentError("AI_DOCUMENT_ARCHIVE_UNSAFE")
            if name.lower().endswith((".xml", ".rels")):
                xml = archive.read(entry)
                # Block DTD/entity declarations before python-docx's hardened
                # lxml parser; normal OOXML needs neither.
                probe = xml.replace(b"\x00", b"").lower()
                if b"<!doctype" in probe or b"<!entity" in probe:
                    raise DocumentError("AI_DOCUMENT_ARCHIVE_UNSAFE")
        if not {"[Content_Types].xml", "word/document.xml"}.issubset(names):
            raise DocumentError("AI_DOCUMENT_INVALID_FILE")
        types = archive.read("[Content_Types].xml").lower()
        if b"macroenabled" in types or b"vba" in types:
            raise DocumentError("AI_DOCUMENT_ARCHIVE_UNSAFE")
        if b"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml" not in types:
            raise DocumentError("AI_DOCUMENT_INVALID_FILE")


def docx_declared_pages(data: bytes) -> int | None:
    """Page count Word stored in docProps/app.xml, when present; never trusted below the length estimate."""
    with ZipFile(BytesIO(data)) as archive:
        if "docProps/app.xml" not in archive.namelist():
            return None
        match = re.search(rb"<(?:\w+:)?Pages>(\d{1,6})</(?:\w+:)?Pages>", archive.read("docProps/app.xml")[:65536])
    return int(match.group(1)) if match else None


def extract_docx(data: bytes, settings: Settings) -> tuple[str, int | None]:
    validate_docx_archive(data, settings)
    document = Document(BytesIO(data))
    if any(next(document.element.iter(qn('w:' + tag)), None) is not None
           for tag in ('ins', 'del', 'moveFrom', 'moveTo')):
        raise DocumentError('AI_DOCUMENT_UNSUPPORTED_STRUCTURE')
    numbering = Numbering(document)
    notes = Notes(document, settings.context_max_document_chars)
    note_numbering = {kind: Numbering(document) for kind in ('footnote', 'endnote')}

    def render_note(note, kind):
        blocks = (Paragraph(child, document) if child.tag == qn('w:p') else Table(child, document)
                  for child in note if child.tag in {qn('w:p'), qn('w:tbl')})
        return bounded_parts(text_blocks(blocks, 1, note_numbering[kind]),
                             settings.context_max_document_chars).replace('\n', ' / ')

    def text_blocks(container, depth=0, lists=None):
        lists = numbering if lists is None else lists
        if depth > 16:
            raise DocumentError('AI_DOCUMENT_INVALID_FILE')
        blocks = container.iter_inner_content() if hasattr(container, 'iter_inner_content') else container
        for block in blocks:
            if isinstance(block, Table):
                def cell_text(cell):
                    return bounded_parts((part.strip() for part in text_blocks(cell, depth + 1, lists) if part.strip()),
                                         settings.context_max_document_chars).replace('\n', ' / ')
                yield from table_lines(block, cell_text)
            else:
                text = lists.prefix(block) + notes.text(block, render_note)
                style = block.style
                heading = re.fullmatch(r'Heading([1-9])', style.style_id or '') if not depth and style else None
                if heading and text.strip() and '\n' not in text and len(text) <= 300:
                    # Preserve a real Word outline heading for the structured
                    # chunker, including headings without a printed number.
                    yield '#' * int(heading[1]) + ' ' + text
                else:
                    yield text

    return bounded_parts(text_blocks(document), settings.context_max_document_chars), None
