from types import SimpleNamespace
from unittest.mock import AsyncMock

import pytest

from app.documents.models import DocumentError
from app.features.knowledge import handlers
from app.features.knowledge.commands import IngestFileCommand


class TestIngestFileCommandHandler:
    async def test_uploaded_request_is_ingested(self, monkeypatch):
        request = SimpleNamespace(headers={"content-type": "multipart/form-data"})
        ingest = AsyncMock(return_value={"document_id": "d1", "pages": 3})
        monkeypatch.setattr(handlers, "ingest_uploaded_document", ingest)

        assert await handlers.IngestFileCommandHandler().handle(IngestFileCommand(request)) == {"document_id": "d1", "pages": 3}
        ingest.assert_awaited_once_with(request)

    async def test_invalid_upload_reaches_the_caller(self, monkeypatch):
        monkeypatch.setattr(handlers, "ingest_uploaded_document", AsyncMock(side_effect=DocumentError("AI_DOCUMENT_INVALID_FILE", 400)))

        with pytest.raises(DocumentError) as error:
            await handlers.IngestFileCommandHandler().handle(IngestFileCommand(SimpleNamespace()))
        assert error.value.code == "AI_DOCUMENT_INVALID_FILE"

    async def test_empty_document_with_zero_pages_is_returned(self, monkeypatch):
        monkeypatch.setattr(handlers, "ingest_uploaded_document", AsyncMock(return_value={"document_id": "d1", "pages": 0}))

        assert await handlers.IngestFileCommandHandler().handle(IngestFileCommand(SimpleNamespace())) == {"document_id": "d1", "pages": 0}
