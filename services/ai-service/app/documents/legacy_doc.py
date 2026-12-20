"""Bounded adapter around word-extractor; uploaded documents are data, never commands."""
from io import BytesIO
import json
import os
import re
from pathlib import Path
import shutil
import subprocess

import olefile

from app.documents.models import DocumentError


def preserve_year_tables(text):
    """Recover legacy Word tabular rows only with an explicit, unambiguous year header."""
    lines = text.splitlines(keepends=True)
    width = 0
    for index, raw in enumerate(lines):
        line = raw.rstrip('\r\n')
        cells = line.removesuffix('\t').split('\t')
        if not 3 <= len(cells) <= 26 or not all(c.strip() for c in cells):
            width = 0
            continue
        years = [c.strip() for c in cells[1:]]
        if all(re.fullmatch(r'(?:19|20)\d{2}', y) for y in years):
            width = len(cells) if len(set(years)) == len(years) else 0
        if width == len(cells):
            lines[index] = ' | '.join(f'Cột {chr(65+j)}: {c.strip()}' for j,c in enumerate(cells)) + raw[len(line):]
        else:
            width = 0
    return ''.join(lines)


def extract_doc(data, settings):
    if not data.startswith(b"\xd0\xcf\x11\xe0\xa1\xb1\x1a\xe1"):
        raise DocumentError("AI_DOCUMENT_INVALID_FILE")
    try:
        with olefile.OleFileIO(BytesIO(data), raise_defects=olefile.DEFECT_INCORRECT) as archive:
            # Reject active/embedded payloads consistently with the DOCX upload policy.
            if any(part.casefold() in {"vba", "macros", "objectpool"}
                   for path in archive.listdir(storages=True) for part in path):
                raise DocumentError("AI_DOCUMENT_ARCHIVE_UNSAFE")
            streams = archive.listdir()
            if len(streams) > settings.document_docx_max_entries or any(archive.get_size(name) > len(data) for name in streams):
                raise DocumentError("AI_DOCUMENT_ARCHIVE_UNSAFE")
            if archive.get_size("WordDocument") > len(data):
                raise DocumentError("AI_DOCUMENT_INVALID_FILE")
            header = archive.openstream("WordDocument").read(32)
            if len(header) != 32 or int.from_bytes(header[:2], "little") != 0xA5EC:
                raise DocumentError("AI_DOCUMENT_INVALID_FILE")
            if int.from_bytes(header[10:12], "little") & 0x8100:
                raise DocumentError("AI_DOCUMENT_INVALID_FILE")
            declared = archive.get_metadata().num_pages
            pages = declared if isinstance(declared, int) and declared > 0 else None
        node = shutil.which("node")
        if node is None:
            raise DocumentError("AI_DOCUMENT_EXTRACTION_FAILED", 503)
        reader = Path(__file__).with_name("doc_reader") / "read.cjs"
        environment = {key: value for key, value in os.environ.items()
                       if key.upper() in {"PATH", "SYSTEMROOT", "WINDIR", "TEMP", "TMP"}}
        completed = subprocess.run([node, "--max-old-space-size=128", str(reader),
            str(settings.document_upload_max_bytes), str(settings.context_max_document_chars)],
            input=data, capture_output=True, timeout=15, check=False, env=environment,
            creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
        if completed.returncode != 0:
            raise DocumentError("AI_DOCUMENT_INVALID_FILE")
        if len(completed.stdout) > settings.context_max_document_chars * 6 + 256:
            raise DocumentError("AI_CONTEXT_DOCUMENT_TOO_LARGE", 413)
        result = json.loads(completed.stdout)
        if result.get("tooLarge"):
            raise DocumentError("AI_CONTEXT_DOCUMENT_TOO_LARGE", 413)
        if not isinstance(result.get("text"), str):
            raise DocumentError("AI_DOCUMENT_INVALID_FILE")
        return preserve_year_tables(result["text"]), pages
    except DocumentError:
        raise
    except subprocess.TimeoutExpired:
        raise DocumentError("AI_DOCUMENT_EXTRACTION_FAILED", 422) from None
    except (OSError, ValueError, KeyError, IndexError, TypeError):
        raise DocumentError("AI_DOCUMENT_INVALID_FILE") from None
