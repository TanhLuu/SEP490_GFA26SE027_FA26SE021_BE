"""RAG uploads use real metadata, tenant and page checks before indexing."""

from contextlib import nullcontext
from io import BytesIO
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

import pytest
from starlette.datastructures import FormData, Headers, UploadFile

from app.core.config import Settings
from app.documents.models import DocumentError, ExtractedDocument
from app.features.knowledge.commands import IngestFileCommand
from app.features.knowledge.handlers import IngestFileCommandHandler
from app.features.knowledge.service import ContextIngestionService


def upload(data, *, other_tenant=False):
    tenant = str(uuid4())
    file = UploadFile(BytesIO(data), filename="guide.txt", headers=Headers({"content-type": "text/plain"}))
    form = FormData(dict(file=file, tenant_id=tenant, external_source_id=tenant,
                         source_type="ASSOCIATION_DOCUMENT", external_document_id="guide", source_version="1"))
    caller = SimpleNamespace(subject="company-membership-service", tenant_id=str(uuid4()) if other_tenant else tenant)
    settings = Settings(
        AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE="ASSOCIATION_DOCUMENT",
        AI_ASSOCIATION_DOCUMENT_MAX_PAGES=25, AI_DOCUMENT_CHARS_PER_PAGE=3000,
        AI_DOCUMENT_UPLOAD_MAX_BYTES=10 * 1024 * 1024,
    )
    state = SimpleNamespace(settings=settings, database=None, document_extraction_limiter=None)
    return IngestFileCommand(SimpleNamespace(
        app=SimpleNamespace(state=state), state=SimpleNamespace(service_call=caller),
        form=lambda **kwargs: nullcontext(form),
    ))


@pytest.fixture
def index(monkeypatch):
    ingest = AsyncMock()
    monkeypatch.setattr(ContextIngestionService, "ingest", ingest)
    return ingest


class TestIngestFileCommandHandler:
    """Only authorized documents inside both limits may reach the index."""

    async def test_N_index_receives_extracted_text_and_version(self, index):
        text = "Hướng dẫn sử dụng thiết bị phòng thí nghiệm."
        command = upload(text.encode())

        _, document, version = await IngestFileCommandHandler().handle(command)

        indexed = index.await_args.args[0]
        assert (indexed.content, indexed.external_document_id, version) == (text, "guide", "1")
        assert str(indexed.tenant_id) == command.request.state.service_call.tenant_id
        assert document.page_count == 1

    async def test_A_other_tenant_cannot_upload(self, index):
        command = upload(b"Private notes", other_tenant=True)

        with pytest.raises(DocumentError) as error:
            await IngestFileCommandHandler().handle(command)

        assert error.value.code == "AI_AUTH_CALLER_FORBIDDEN"
        index.assert_not_awaited()

    async def test_B_last_permitted_page_is_indexed(self, index):
        command = upload(b"x" * (25 * 3000))

        _, document, _ = await IngestFileCommandHandler().handle(command)

        assert document.page_count == 25
        index.assert_awaited_once()

    async def test_B_exactly_ten_mib_reaches_extraction(self, monkeypatch, index):
        # Isolate the byte limit from the independent limit on extracted text.
        size = 10 * 1024 * 1024
        command = upload(b"x" * size)

        def extract(data, filename, content_type, settings):
            assert len(data) == size
            return ExtractedDocument("TXT", filename, "Study notes", 11)

        monkeypatch.setattr("app.documents.upload.extract_document", extract)
        await IngestFileCommandHandler().handle(command)

        index.assert_awaited_once()

    @pytest.mark.parametrize(("size", "code"), [
        (25 * 3000 + 1, "AI_DOCUMENT_TOO_MANY_PAGES"),
        (10 * 1024 * 1024 + 1, "AI_DOCUMENT_FILE_TOO_LARGE"),
    ])
    async def test_B_over_limit_is_never_indexed(self, index, size, code):
        command = upload(b"x" * size)

        with pytest.raises(DocumentError) as error:
            await IngestFileCommandHandler().handle(command)

        assert (error.value.code, error.value.status) == (code, 413)
        index.assert_not_awaited()
