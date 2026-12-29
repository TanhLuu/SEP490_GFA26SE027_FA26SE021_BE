"""Retrieval checks against expected passages in all supported upload formats."""
from hashlib import sha256
from pathlib import Path

from docx import Document
import pytest

from app.db.tenancy import tenant_scope
from app.features.knowledge.hybrid_context_retriever import HybridContextRetriever
from app.features.knowledge.postgres_context_retriever import PostgresContextRetriever
from app.features.knowledge.schemas import RetrievalRequest
from tests.documents.files import docx_bytes, marked
from tests.integration.file_pipeline import upload

pytestmark = [pytest.mark.integration, pytest.mark.mf05]
MIME_DOCX = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
DOC = Path(__file__).parents[1] / "fixtures/documents/membership-policy.doc"
SUPPORT = "Ban Tiếp nhận phụ trách hỗ trợ hồ sơ doanh nghiệp vào các buổi sáng."
SURVEY = "Khảo sát hài lòng được mở vào tuần đầu mỗi tháng."
REVIEW = "Thời gian kiểm định chứng từ kết thúc vào ngày 20/12/2026."
FEE = "3.000.000 đồng"
RENEWAL = "Hội phí gia hạn là 1.200.000 đồng cho một năm."
FINANCE = "Trưởng ban tài chính là ông Trần Văn Minh."
QUERIES = (
    ("txt", "Hỗ trợ hồ sơ doanh nghiệp liên hệ ai?", SUPPORT),
    ("txt", "ho tro ho so doanh nghiep lien he ai?", SUPPORT),
    ("txt", "Khảo sát hài lòng mở lúc nào?", SURVEY),
    ("txt", "khao sat hai long mo luc nao?", SURVEY),
    ("docx", "Thời gian kiểm định chứng từ là khi nào?", REVIEW),
    ("docx", "thoi gian kiem dinh chung tu la khi nao?", REVIEW),
    ("docx", "Hội phí năm 2026 của An Bình là bao nhiêu?", FEE),
    ("docx", "hoi phi nam 2026 cua An Binh la bao nhieu?", FEE),
    ("doc", "Hội phí gia hạn bao nhiêu?", RENEWAL),
    ("doc", "hoi phi gia han bao nhieu?", RENEWAL),
    ("doc", "Trưởng ban tài chính là ai?", FINANCE),
    ("doc", "truong ban tai chinh la ai?", FINANCE),
)


async def uploaded_corpus(host, tenant):
    text = f"Điều 1. Liên lạc\n{SUPPORT}\nĐiều 2. Khảo sát\n{SURVEY}"
    word = Document()
    word.add_heading("Kiểm định", level=1)
    word.add_paragraph(REVIEW)
    word.add_heading("Bảng hội phí", level=1)
    table = word.add_table(rows=2, cols=2)
    table.cell(0, 0).text = "Doanh nghiệp"
    table.cell(0, 1).text = "Hội phí năm 2026"
    table.cell(1, 0).text = "An Bình"
    table.cell(1, 1).text = FEE
    marked(table.rows[0])
    files = (
        ("txt", text.encode("utf-8"), "text/plain", "Quy chế hồ sơ"),
        ("docx", docx_bytes(word), MIME_DOCX, "Bảng hội phí và kiểm định"),
        ("doc", DOC.read_bytes(), "application/msword", "Quy định hội viên Hòa Bình"),
    )
    documents = {}
    for kind, data, mime, title in files:
        response, identity = await upload(host, tenant, data, "gold." + kind, mime, title=title)
        assert response.status_code == 200, response.text
        documents[kind] = identity
    return documents


async def measure(retriever, tenant, documents):
    misses = []
    for kind, question, excerpt in QUERIES:
        request = RetrievalRequest(
            tenant_id=tenant, query=question, source_types=("ASSOCIATION_DOCUMENT",),
            association_document_ids=tuple(documents.values()), top_k=5,
        )
        with tenant_scope(tenant):
            hits = await retriever.retrieve(request)
        if not any(hit.external_document_id == documents[kind] and excerpt in hit.content for hit in hits):
            misses.append(question)
    return misses


async def test_keyword_hit_at_five_for_supported_uploads(ai_host):
    tenant = await ai_host.tenant()
    documents = await uploaded_corpus(ai_host, tenant)
    misses = await measure(PostgresContextRetriever(ai_host.database, ai_host.settings), tenant, documents)
    print(f"Keyword Hit@5: {len(QUERIES) - len(misses)}/{len(QUERIES)}")
    assert not misses, misses


@pytest.mark.parametrize("retriever_type", [PostgresContextRetriever, HybridContextRetriever])
async def test_keyword_fallback_keeps_literal_match_first_and_respects_selection(ai_host, retriever_type):
    tenant = await ai_host.tenant()
    # Without stored embeddings, the hybrid path must find these via keywords.
    literal = await ai_host.document(tenant, "Le Dan phụ trách tổng hợp biên bản.", index=False)
    exact_name = await ai_host.document(tenant, "Lê Đan phụ trách đối soát.", index=False)
    original = "Lệ Dân quản lý văn thư hiệp hội."
    variant = await ai_host.document(tenant, original, index=False)
    await ai_host.document(tenant, "Lễ Đàn phụ trách nội dung ngoài phạm vi đã chọn.", index=False)
    retriever = retriever_type(ai_host.database, ai_host.settings)
    request = RetrievalRequest(
        tenant_id=tenant, query="Le Dan", source_types=("ASSOCIATION_DOCUMENT",),
        association_document_ids=(literal, exact_name, variant), top_k=4,
    )
    with tenant_scope(tenant):
        hits = await retriever.retrieve(request)
        specific = await retriever.retrieve(request.model_copy(update={"query": "Lê Đan"}))
        different_name = await retriever.retrieve(request.model_copy(update={
            "query": "Lê Đan", "association_document_ids": (variant,),
        }))
    assert len(hits) == 3 and hits[0].external_document_id == literal
    assert {hit.external_document_id for hit in hits[1:]} == {exact_name, variant}
    hit = next(hit for hit in hits if hit.external_document_id == variant)
    assert original in hit.content
    assert hit.content_sha256 == sha256(hit.content.encode("utf-8")).hexdigest()
    assert [hit.external_document_id for hit in specific] == [exact_name]
    assert not different_name
