from contextlib import asynccontextmanager
from io import BytesIO
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4
import anyio
import pytest
from docx import Document
from starlette.datastructures import FormData, UploadFile, Headers
from app.core.config import Settings
from app.documents.upload import ingest_uploaded_document
from app.features.knowledge.service import ContextIngestionService


def request(content, kind, title='Quy định hội viên'):
    data = content.encode('utf-8')
    mime = 'text/plain'
    if kind == 'docx':
        document = Document()
        document.add_paragraph(content)
        stream = BytesIO()
        document.save(stream)
        data = stream.getvalue()
        mime = 'application/vnd.openxmlformats-officedocument.wordprocessingml.document'
    tenant = str(uuid4())
    form = FormData({'tenant_id': tenant, 'source_type': 'ASSOCIATION_DOCUMENT',
        'external_source_id': tenant, 'external_document_id': str(uuid4()),
        'source_version': '1', 'title': title,
        'file': UploadFile(BytesIO(data), filename='policy.' + kind, size=len(data),
                           headers=Headers({'content-type': mime}))})
    @asynccontextmanager
    async def read_form(**kwargs):
        try:
            yield form
        finally:
            await form.close()
    return SimpleNamespace(form=read_form,
        state=SimpleNamespace(service_call=SimpleNamespace(tenant_id=tenant, subject='company-membership-service')),
        app=SimpleNamespace(state=SimpleNamespace(settings=Settings().model_copy(update={"association_document_source_type":"ASSOCIATION_DOCUMENT"}), database=None,
            document_extraction_limiter=anyio.CapacityLimiter(1))))


@pytest.mark.parametrize('kind', ['txt', 'docx'])
@pytest.mark.parametrize('preview', [False, True])
@pytest.mark.parametrize('text', [
    'The annual membership fee is required.',
    'Doanh nghiệp cần nộp hồ sơ. The annual fee is required.',
    'Le paiement annuel est obligatoire.',
])
async def test_document_language_does_not_restrict_extraction_or_ingestion(monkeypatch, kind, preview, text):
    ingest = AsyncMock()
    monkeypatch.setattr(ContextIngestionService, 'ingest', ingest)
    _, document, _ = await ingest_uploaded_document(request(text, kind, 'Membership policy'), preview=preview)
    assert text in document.text
    if preview:
        ingest.assert_not_awaited()
    else:
        ingest.assert_awaited_once()
        assert text in ingest.await_args.args[0].content


@pytest.mark.parametrize('kind', ['txt', 'docx'])
async def test_vietnamese_names_and_terms_survive_preview_unchanged(kind):
    text = 'Ông John Smith giới thiệu API của Microsoft cho doanh nghiệp Việt Nam.'
    _, document, _ = await ingest_uploaded_document(request(text, kind), preview=True)
    assert text in document.text


async def test_existing_document_reactivation_uses_metadata_without_reading_text():
    target = SimpleNamespace(id=uuid4(), source_version='1', is_active=False)
    source = SimpleNamespace(id=uuid4(), is_active=False)
    session = SimpleNamespace(scalar=AsyncMock(return_value=source), flush=AsyncMock(),
        scalars=AsyncMock(return_value=SimpleNamespace(all=lambda: [target])))
    @asynccontextmanager
    async def begin():
        yield session
    database = SimpleNamespace(sessions=SimpleNamespace(begin=begin))
    settings = Settings().model_copy(update={'association_document_source_type': 'ASSOCIATION_DOCUMENT'})
    await ContextIngestionService(database, settings).set_document_active(
        uuid4(), 'ASSOCIATION_DOCUMENT', 'association-a', 'document-a', '1', True)
    assert target.is_active and source.is_active
    session.scalars.assert_awaited_once()
