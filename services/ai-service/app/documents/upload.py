"""Multipart handling is kept out of the route and feeds one existing command."""
from functools import partial

import anyio
from pydantic import ValidationError
from python_multipart.exceptions import MultipartParseError
from starlette.datastructures import UploadFile
from starlette.exceptions import HTTPException

from app.documents.models import DocumentError
from app.documents.extractors import docx_declared_pages
from app.documents.service import association_extraction_settings, enforce_association_pages, extract_document, require_association_type, validate_filename_type
from app.features.knowledge.schemas import ContextIngestionRequest
from app.features.knowledge.service import ContextIngestionService

UPLOAD_PATH = "/internal/ai/context/files"
UPLOAD_PATHS = {UPLOAD_PATH, UPLOAD_PATH + "/preview"}
MULTIPART_OVERHEAD_BYTES = 65536

_FIELDS = {"tenant_id", "source_type", "external_source_id", "external_document_id", "source_version", "title", "expires_at"}
_REQUIRED = _FIELDS - {"title", "expires_at"}
UPLOAD_OPENAPI = {"requestBody": {"required": True, "content": {"multipart/form-data": {"schema": {
    "type": "object", "additionalProperties": False,
    "required": ["file", *sorted(_REQUIRED)],
    "properties": {"file": {"type": "string", "format": "binary"},
                   "tenant_id": {"type": "string", "format": "uuid"},
                   "expires_at": {"type": "string", "format": "date-time"},
                   **{name: {"type": "string"} for name in _FIELDS - {"tenant_id", "expires_at"}}},
}}}}}


async def ingest_uploaded_document(request, *, preview=False):
    settings = request.app.state.settings
    try:
        # ASGI middleware authenticates and counts TOTAL bytes before parsing.
        # Starlette spools files; max_part_size covers non-file fields only.
        async with request.form(max_files=1, max_fields=7, max_part_size=4096) as form:
            entries = form.multi_items()
            names = [name for name, _ in entries]
            if (len(set(names)) != len(names) or set(names) - (_FIELDS | {"file"})
                    or not (_REQUIRED | {"file"}).issubset(names)):
                raise DocumentError("AI_DOCUMENT_INVALID_FILE", 400)
            upload = form["file"]
            if not isinstance(upload, UploadFile) or any(not isinstance(form[name], str) for name in names if name != "file"):
                raise DocumentError("AI_DOCUMENT_INVALID_FILE", 400)
            metadata = {name: form[name] for name in _FIELDS if name in form}
            if metadata.get("expires_at") == "":
                metadata["expires_at"] = None
            try:
                # Validate context metadata before parser work; final content
                # replaces this harmless placeholder and uses the same DTO.
                command = ContextIngestionRequest(**metadata, content="pending extraction")
            except ValidationError:
                raise DocumentError("AI_DOCUMENT_INVALID_FILE", 400) from None
            call = getattr(request.state, "service_call", None)
            if call is None or call.tenant_id != str(command.tenant_id):
                raise DocumentError("AI_AUTH_CALLER_FORBIDDEN", 403)
            if command.source_type == settings.association_document_source_type and (
                call.subject != "company-membership-service" or command.external_source_id != call.tenant_id):
                raise DocumentError("AI_AUTH_CALLER_FORBIDDEN", 403)
            validate_filename_type(upload.filename, upload.content_type)
            association = command.source_type == settings.association_document_source_type
            if association:
                require_association_type(upload.filename)
            if upload.size is not None and upload.size > settings.document_upload_max_bytes:
                raise DocumentError("AI_DOCUMENT_FILE_TOO_LARGE", 413)
            data = await upload.read(settings.document_upload_max_bytes + 1)
            if len(data) > settings.document_upload_max_bytes:
                raise DocumentError("AI_DOCUMENT_FILE_TOO_LARGE", 413)
            # Dedicated finite thread limiter: parser work never runs on the
            # event loop; cancellation waits for cleanup (threads cannot kill
            # arbitrary parser CPU). No custom executor or durable job queue.
            extraction_settings = association_extraction_settings(settings) if association else settings
            document = await anyio.to_thread.run_sync(
                partial(extract_document, data, upload.filename, upload.content_type, extraction_settings),
                limiter=request.app.state.document_extraction_limiter,
            )
            if association:
                declared = docx_declared_pages(data) if document.detected_file_type == "DOCX" else None
                document = enforce_association_pages(document, settings, declared)
            if preview:
                return None, document, command.source_version
            result = await ContextIngestionService(request.app.state.database, extraction_settings).ingest(
                command.model_copy(update={"content": document.text}))
            return result, document, command.source_version
        # Context manager closes/unlinks spooled temporary files on all paths.
    except (HTTPException, MultipartParseError):
        raise DocumentError("AI_DOCUMENT_INVALID_FILE", 400) from None
