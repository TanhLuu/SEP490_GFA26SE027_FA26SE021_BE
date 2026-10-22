import json
import logging
from uuid import UUID, uuid4

import httpx
import pytest
from pydantic import ValidationError
from sqlalchemy import func, select
from starlette.datastructures import UploadFile

from app.core.config import Settings
from app.documents.models import DocumentError
from app.documents.service import extract_document
from app.main import create_app
from app.models import AiContextChunk, AiContextDocument, AiExecution
from app.schemas.context import RetrievalRequest
from app.services.postgres_context_retriever import PostgresContextRetriever
from advisory_helpers import configure_provider, rows_json
from conftest import migrate, test_database_url as database_url
from controlled_provider import controlled_provider
from document_fixtures import docx_bytes, pdf_bytes, zip_bytes
from service_tokens import ServiceTokens


def test_document_extraction_security_and_format_workflow(caplog):
    settings = Settings(AI_ENVIRONMENT="Test")
    fixtures = ((b"\xef\xbb\xbfUTF-8 foundation\r\nTi\xe1\xba\xbfng Vi\xe1\xbb\x87t", "reference.txt", "TXT", None),
                (pdf_bytes(), "reference.pdf", "PDF", 1), (docx_bytes(), "reference.docx", "DOCX", None))
    for raw, name, kind, pages in fixtures:
        extracted = extract_document(raw, name, "application/octet-stream", settings)
        assert extracted.detected_file_type == kind and extracted.page_count == pages
        assert extracted.extracted_character_count == len(extracted.text) and extracted.text
        assert extracted.text not in repr(extracted)
    assert "TABLE-VEGA-6382" in extract_document(docx_bytes(), "reference.docx", None, settings).text
    cases = [(b"plain", name, settings, "AI_DOCUMENT_UNSUPPORTED_TYPE") for name in ("a.docm", "a.xlsx", "a.pptx", "a.zip", "a.html", "a.png")]
    cases.append((b"plain", "a.doc", settings, "AI_DOCUMENT_INVALID_FILE"))
    cases += [(b"plain", name, settings, "AI_DOCUMENT_INVALID_FILE") for name in ("../a.txt", "/a.txt", "C:\\a.txt", "a\x00.txt", "x"*256+".txt")]
    cases += [(raw, "a.txt", settings, code) for raw, code in (
        (b"", "AI_DOCUMENT_TEXT_NOT_FOUND"), (b" \r\n", "AI_DOCUMENT_TEXT_NOT_FOUND"),
        (b"\xff\xfeA\x00", "AI_DOCUMENT_INVALID_FILE"), (b"bad\x00binary", "AI_DOCUMENT_INVALID_FILE"),
        (b"bad\x01binary", "AI_DOCUMENT_INVALID_FILE"))]
    cases += [(raw, "a.pdf", custom, code) for raw, custom, code in (
        (b"fake PDF", settings, "AI_DOCUMENT_INVALID_FILE"), (b"%PDF-corrupted", settings, "AI_DOCUMENT_INVALID_FILE"),
        (pdf_bytes(encrypted=True), settings, "AI_DOCUMENT_INVALID_FILE"),
        (pdf_bytes(image_only=True), settings, "AI_DOCUMENT_TEXT_NOT_FOUND"),
        (pdf_bytes(pages=2), settings.model_copy(update={"document_pdf_max_pages":1}), "AI_DOCUMENT_TOO_MANY_PAGES"))]
    cases += [(raw, "a.docx", custom, code) for raw, custom, code in (
        (b"fake DOCX", settings, "AI_DOCUMENT_INVALID_FILE"), (b"PK\x03\x04broken", settings, "AI_DOCUMENT_INVALID_FILE"),
        (zip_bytes([("../escape", "x")]), settings, "AI_DOCUMENT_ARCHIVE_UNSAFE"),
        (zip_bytes([("/absolute", "x")]), settings, "AI_DOCUMENT_ARCHIVE_UNSAFE"),
        (zip_bytes([("a", "x"), ("b", "x"), ("c", "x")]), settings.model_copy(update={"document_docx_max_entries":2}), "AI_DOCUMENT_ARCHIVE_UNSAFE"),
        (zip_bytes([("a", "x"*2000)]), settings.model_copy(update={"document_docx_max_uncompressed_bytes":1024}), "AI_DOCUMENT_ARCHIVE_UNSAFE"),
        (zip_bytes([("a", "x"*5000)]), settings, "AI_DOCUMENT_ARCHIVE_UNSAFE"),
        (zip_bytes([("word/document.xml", "<!DOCTYPE x [<!ENTITY y SYSTEM 'file:///private'>]>")]), settings, "AI_DOCUMENT_ARCHIVE_UNSAFE"),
        (zip_bytes([("word/vbaProject.bin", "x")]), settings, "AI_DOCUMENT_ARCHIVE_UNSAFE"))]
    cases.append((b"x"*1025, "a.txt", settings.model_copy(update={"document_upload_max_bytes":1024}), "AI_DOCUMENT_FILE_TOO_LARGE"))
    for raw, name, custom, code in cases:
        with pytest.raises(DocumentError) as failure: extract_document(raw, name, None, custom)
        assert failure.value.code == code and str(failure.value) == code
    with pytest.raises(DocumentError) as mismatch: extract_document(pdf_bytes(), "a.pdf", "text/plain", settings)
    assert mismatch.value.status == 415
    for options in ({"AI_DOCUMENT_UPLOAD_MAX_BYTES":0}, {"AI_DOCUMENT_PDF_MAX_PAGES":501},
                    {"AI_DOCUMENT_DOCX_MAX_COMPRESSION_RATIO":float("inf")}, {"AI_DOCUMENT_DOCX_MAX_ENTRIES":0}):
        with pytest.raises(ValidationError): Settings(**options)
    assert "file:///private" not in caplog.text and "PDF-NEBULA-3819" not in caplog.text


async def test_authenticated_document_upload_and_rag_workflow(tmp_path, monkeypatch, caplog):
    caplog.set_level(logging.DEBUG)
    url = database_url("upload"); migrate(url, "downgrade", "base"); migrate(url)
    keys = ServiceTokens(tmp_path / "public.pem")
    settings = keys.settings(connection=url, AI_DOCUMENT_UPLOAD_MAX_BYTES=65536,
                             AI_CONTEXT_CHUNK_SIZE_CHARS=120, AI_CONTEXT_CHUNK_OVERLAP_CHARS=20)
    application = create_app(settings)
    closed = []
    original_close = UploadFile.close
    async def close(upload):
        await original_close(upload); closed.append(upload.file.closed)
    monkeypatch.setattr(UploadFile, "close", close)
    tenant, other = uuid4(), uuid4()
    headers = {"Authorization":"Bearer "+keys.tenant_token(tenant), "X-Correlation-Id":"upload-test"}
    metadata = {"tenant_id":str(tenant), "source_type":"APPROVED_UPLOAD", "external_source_id":"files",
                "external_document_id":"txt", "source_version":"v1", "title":"Approved synthetic document"}
    files = (("txt", b"solar evidence ORANGE-COMET-7421 "+b"solar collaboration details "*12),
             ("pdf", pdf_bytes("nebula evidence PDF-NEBULA-3819")), ("docx", docx_bytes()))
    async with application.router.lifespan_context(application):
        database = application.state.database
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=application), base_url="http://test") as client:
            async def upload(extension, raw, *, data=None, auth=None):
                return await client.post("/internal/ai/context/files", headers=auth if auth is not None else headers,
                    data=data if data is not None else {**metadata, "external_document_id":extension},
                    files={"file":("reference."+extension, raw, "application/octet-stream")})
            before = await rows_json(database)
            for auth in ({}, {"Authorization":"Bearer malformed", "X-Correlation-Id":"upload-test"}):
                assert (await upload("txt", files[0][1], auth=auth)).status_code == 401
            assert await rows_json(database) == before
            result_ids = []
            for extension, raw in files:
                result = await upload(extension, raw)
                assert result.status_code == 200, result.text
                payload = result.json(); result_ids.append(UUID(payload["document_id"]))
                assert payload["detected_file_type"] == extension.upper() and payload["chunk_count"] >= 1
                assert payload["extracted_character_count"] > 0 and payload["source_version"] == "v1"
                assert result.headers["Cache-Control"] == "no-store"
                assert not {"content", "chunks", "text", "connection_string"} & set(payload)
                replay = await upload(extension, raw)
                assert replay.status_code == 200 and replay.json()["duplicate"] and replay.json()["document_id"] == payload["document_id"]
            assert (await upload("txt", b"different same-version content")).status_code == 409
            retrieval = PostgresContextRetriever(database, settings)
            for word in ("solar", "nebula", "aurora", "vega"):
                hits = await retrieval.retrieve(RetrievalRequest(tenant_id=tenant, query=word))
                assert hits and all(hit.document_id in result_ids for hit in hits)
                assert not await retrieval.retrieve(RetrievalRequest(tenant_id=other, query=word))
            async with database.sessions() as session:
                assert await session.scalar(select(func.count()).select_from(AiContextDocument)) == 3
                chunks = (await session.scalars(select(AiContextChunk))).all()
                assert all(chunk.search_vector and chunk.character_count <= 120 for chunk in chunks)
                assert all(chunk.token_estimate == (chunk.character_count+3)//4 for chunk in chunks)
            # Assistant answers are Vietnamese prose without numbers absent from the evidence.
            with controlled_provider("Tài liệu tinh vân nêu bằng chứng tham khảo.", "synthetic-only") as provider:
                await configure_provider(database, provider, tenant, other)
                answer_body = {"tenant_id":str(tenant), "user_message":"What does the nebula document say?", "retrieval_query":"nebula"}
                answered = await client.post("/internal/ai/assistant/answer", headers=headers, json=answer_body)
                assert answered.status_code == 200 and answered.json()["content"] == "Tài liệu tinh vân nêu bằng chứng tham khảo."
                assert "PDF-NEBULA-3819" in json.dumps(provider.calls[0]["payload"]) and "TABLE-VEGA-6382" not in json.dumps(provider.calls[0]["payload"])
                isolated = await client.post("/internal/ai/assistant/answer", headers=headers, json={**answer_body,"tenant_id":str(other)})
                assert isolated.status_code == 404 and len(provider.calls) == 1
                async with database.sessions() as session:
                    execution = await session.get(AiExecution, UUID(answered.json()["execution_id"]))
                    assert (execution.input_tokens, execution.output_tokens, execution.total_tokens) == (5, 7, 12)
            updated = await upload("txt", b"solar updated comet reference", data={**metadata,"source_version":"v2"})
            assert updated.status_code == 200
            assert (await upload("txt", files[0][1])).json()["duplicate"]
            async with database.sessions() as session:
                assert not (await session.get(AiContextDocument, result_ids[0])).is_active
            assert all(hit.source_version == "v2" for hit in await retrieval.retrieve(RetrievalRequest(tenant_id=tenant,query="solar")))
            before_failures = await rows_json(database)
            for extension, raw, data in (("txt", b"x"*65537, None), ("pdf", pdf_bytes(image_only=True), None),
                    ("docx", zip_bytes([("../escape", "x")]), None), ("txt", b"safe", {**metadata,"provider_url":"http://evil"})):
                failure = await upload(extension, raw, data=data)
                assert failure.status_code in {400, 413, 422} and set(failure.json()) == {"code","message","correlation_id"}
                assert "http://evil" not in failure.text and "../escape" not in failure.text
            duplicate_fields = [(name, (None, value)) for name, value in metadata.items()]
            duplicate_fields += [("source_version", (None, "v2")), ("file", ("a.txt", b"safe"))]
            assert (await client.post("/internal/ai/context/files", headers=headers, files=duplicate_fields)).status_code == 400
            assert (await client.post("/internal/ai/context/files", headers=headers, data=metadata,
                files=[("file", ("a.txt", b"safe")), ("file", ("b.txt", b"safe"))])).status_code == 400
            malformed = await client.post("/internal/ai/context/files", headers={**headers,"Content-Type":"multipart/form-data"}, content=b"broken")
            assert malformed.status_code == 400
            # ASGITransport deliberately allows a false/absent Content-Length:
            # enforce observed bytes as well as the early header guard.
            async def oversized():
                for _ in range(129): yield b"x"*1024
            for length in (None, "1"):
                streamed_headers = {**headers,"Content-Type":"multipart/form-data; boundary=controlled"}
                if length is not None: streamed_headers["Content-Length"] = length
                failure = await client.post("/internal/ai/context/files", headers=streamed_headers, content=oversized())
                assert failure.status_code == 413 and failure.json()["code"] == "AI_DOCUMENT_FILE_TOO_LARGE"
            ordinary = await client.put("/internal/ai/context/documents", headers={**headers,"Content-Type":"application/json"}, content=b"x"*262145)
            assert ordinary.status_code == 413 and ordinary.json()["code"] == "AI_REQUEST_TOO_LARGE"
            assert await rows_json(database) == before_failures
            schema = (await client.get("/swagger/v1/swagger.json")).json()
            operation = schema["paths"]["/internal/ai/context/files"]["post"]
            assert operation["security"] == [{"ServiceBearer":[]}]
            assert "multipart/form-data" in operation["requestBody"]["content"]
    assert closed and all(closed)
    assert headers["Authorization"] not in caplog.text and "ORANGE-COMET-7421" not in caplog.text and "Grounded synthetic answer" not in caplog.text
