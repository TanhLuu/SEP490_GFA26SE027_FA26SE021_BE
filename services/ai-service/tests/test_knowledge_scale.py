from dataclasses import replace
from contextlib import asynccontextmanager
from io import BytesIO
from pathlib import Path
from types import SimpleNamespace
from uuid import uuid4

import pytest
from docx import Document
from sqlalchemy.dialects import postgresql

from usage_policy_helpers import PolicySettings as Settings
from app.documents.models import DocumentError
from app.documents.service import extract_document, association_extraction_settings, enforce_association_pages, require_association_type
from app.schemas.execution import ContextCitation
from app.services.assistant_evidence import verbatim_answer, followup_query, output_token_limit, insufficient_answer, extractive_summary
from app.services.cache_manifest import context_manifest
from app.services.errors import ExecutionError
from app.services.output_validation import AssistantOutputValidator, EvidenceBoundOutputValidator


def settings():
    return Settings(_env_file=None, AI_ASSOCIATION_DOCUMENT_MAX_PAGES=100)


def test_only_supported_association_extensions():
    for name in ("text.txt", "WORD.DOCX", "legacy.doc", "quy-che.txt", "DIEU-LE.DOCX"):
        require_association_type(name)


def test_other_association_formats_remain_blocked():
    for index, name in enumerate(("scan.pdf", "macro.docm", "book.xls", "text.rtf", "image.png", "dieu-le.pdf", "anh.png", "noext", None)):
        with pytest.raises(DocumentError) as error:
            require_association_type(name)
        assert (error.value.code, error.value.status) == ("AI_DOCUMENT_UNSUPPORTED_TYPE", 415), f"invalid file type {index}"


def test_real_txt_100_pages_accepted_and_101st_page_rejected():
    policy = settings()
    extracted = extract_document(("Đ" * 300000).encode(), "large.txt", "text/plain", association_extraction_settings(policy))
    assert enforce_association_pages(extracted, policy).page_count == 100
    extracted = extract_document(("Đ" * 300001).encode(), "large.txt", "text/plain", association_extraction_settings(policy))
    with pytest.raises(DocumentError, match="AI_DOCUMENT_TOO_MANY_PAGES"):
        enforce_association_pages(extracted, policy)
    assert policy.context_max_document_chars == 100000  # unrelated projections retain their own budget


def test_docx_over_previous_15_page_limit_is_read_with_new_budget():
    buffer = BytesIO()
    document = Document()
    for index in range(1600):
        document.add_paragraph(f"Điều khoản số {index}: Chính sách áp dụng cho hội viên trong năm 2026. Nội dung kiểm thử {index * 7919}.")
    document.save(buffer)
    policy = settings()
    result = enforce_association_pages(extract_document(buffer.getvalue(), "policy.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", association_extraction_settings(policy)), policy)
    assert 15 < result.page_count <= 100 and result.extracted_character_count > 100000


@pytest.mark.parametrize("name", ["test01.doc", "test03.doc"])
def test_real_legacy_word_fixture_is_read_without_office(name):
    path = Path(__file__).parent / "fixtures" / "legacy_word" / name
    policy = settings()
    result = enforce_association_pages(extract_document(path.read_bytes(), name, "application/msword", association_extraction_settings(policy)), policy)
    assert result.detected_file_type == "DOC" and result.extracted_character_count > 100 and result.page_count <= 100


def test_renaming_text_to_doc_does_not_bypass_binary_validation():
    with pytest.raises(DocumentError):
        extract_document(b"Not a Word document", "fake.doc", "application/msword", settings())


def test_ten_mb_guard_runs_before_any_parser():
    with pytest.raises(DocumentError, match="AI_DOCUMENT_FILE_TOO_LARGE"):
        extract_document(b"x" * (settings().document_upload_max_bytes + 1), "large.doc", "application/msword", settings())


def citation(text, identity="document", title="Quy chế hội phí"):
    return ContextCitation("ASSOCIATION_DOCUMENT", "tenant", identity, title, text, .8, "1")


def test_verbatim_fact_answer_requires_unambiguous_scope_and_never_computes_a_value():
    fee = "Phí hội viên là 1.200.000 đồng mỗi năm."
    hits = (citation(fee),)
    assert verbatim_answer("Phí hội viên bao nhiêu?", hits, ("document",)) == fee
    assert verbatim_answer("Phí hội viên bao nhiêu?", hits, ("document", "other")) is None
    assert verbatim_answer('Theo "Quy chế hội phí", phí hội viên bao nhiêu?', hits, ("document", "other")) == fee
    assert verbatim_answer("Phí hội viên bao nhiêu?", hits + (citation("Phí hội viên là 2.000.000 đồng mỗi năm."),), ("document",)) is None
    assert verbatim_answer("Hãy tính tổng phí ba năm", hits, ("document",)) is None


def test_followup_retrieval_retains_the_recent_question_without_copying_old_answer_facts():
    history = [SimpleNamespace(role="ASSISTANT",content="Không lấy câu trả lời cũ làm nguồn"), SimpleNamespace(role="USER",content="Chương trình Cầu nối xanh 2026 có gì?")]
    query = followup_query("Hạn đăng ký chương trình này khi nào?", history)
    assert "Cầu nối xanh 2026" in query and "Không lấy" not in query
    policy = Settings(_env_file=None, AI_ASSISTANT_SUMMARY_MAX_OUTPUT_TOKENS=768,
                      AI_ASSISTANT_MAX_OUTPUT_TOKENS=384)
    assert output_token_limit("Tóm tắt tài liệu", policy) == 768
    assert output_token_limit("Phí hội viên bao nhiêu?", policy) == 384


def test_missing_information_is_not_a_negative_claim_and_is_scoped_to_one_document():
    hits = (citation("Tài liệu không cung cấp lãi suất vay vốn, khoản tài trợ hoặc số tài khoản ngân hàng."),)
    answer = insufficient_answer("Chương trình có hỗ trợ vay với lãi suất 0% không?", hits, ("document",))
    assert answer and "chưa xác nhận" in answer and "không hỗ trợ" not in answer
    assert insufficient_answer("Có miễn phí tham dự không?", hits, ("document",)) is None
    assert insufficient_answer("Lãi suất vay vốn bao nhiêu?", hits, ("document", "other")) is None
    assert insufficient_answer("Lãi suất vay vốn bao nhiêu?", hits, ("different",)) is None
    shortlist = (citation("Tài liệu không cung cấp lãi suất vay vốn, danh sách doanh nghiệp trúng tuyển hoặc quyền ưu tiên."),)
    assert insufficient_answer("Mỗi doanh nghiệp được cử tối đa bao nhiêu người và có cần đặt cọc không?", shortlist, ("document",)) is None


def test_legacy_reader_timeout_and_encrypted_file_are_rejected(monkeypatch):
    import subprocess
    from app.documents import legacy_doc
    path = Path(__file__).parent / "fixtures" / "legacy_word" / "test01.doc"
    def timeout(*args, **kwargs):
        raise subprocess.TimeoutExpired("node", 15)
    monkeypatch.setattr(legacy_doc.subprocess, "run", timeout)
    with pytest.raises(DocumentError, match="AI_DOCUMENT_EXTRACTION_FAILED"):
        legacy_doc.extract_doc(path.read_bytes(), settings())
    with BytesIO(path.read_bytes()) as buffer:
        with legacy_doc.olefile.OleFileIO(buffer, write_mode=True) as archive:
            stream = bytearray(archive.openstream("WordDocument").read())
            stream[11] |= 1  # fEncrypted
            archive.write_stream("WordDocument", bytes(stream))
        encrypted = buffer.getvalue()
    with pytest.raises(DocumentError, match="AI_DOCUMENT_INVALID_FILE"):
        legacy_doc.extract_doc(encrypted, settings())


def test_summary_extracts_only_complete_source_sentences_with_unambiguous_scope():
    source = "Chương trình hỗ trợ doanh nghiệp tìm đối tác cung ứng bao bì thân thiện môi trường.\nThời gian tiếp nhận đăng ký bắt đầu vào ngày 21/10/2026 và kết thúc ngày 28/10/2026.\nĐoạn cuối bị cắt"
    hits = (citation(source),)
    result = extractive_summary("Tóm tắt chương trình và những điều doanh nghiệp cần lưu ý.", hits, ("document",), source)
    assert result and "phần tài liệu tìm được" in result and "Đoạn cuối" not in result
    assert all(sentence in source for sentence in result.split("\n\n")[1:])
    assert extractive_summary("Tóm tắt", hits, ("document", "other"), source) is None
    assert extractive_summary("Tóm tắt điều kiện tài trợ", hits, ("document",), source) is None


def test_numeric_grounding_keeps_dates_amounts_and_omits_only_valid_citation_markers():
    validator = EvidenceBoundOutputValidator(AssistantOutputValidator(4000), 1, "Phí hội viên 1.200.000 đồng. Hạn 28/10/2026, lúc 09:00, tối đa 18 doanh nghiệp.")
    assert validator.validate("Phí hội viên là 1200000 đồng [1].") == "Phí hội viên là 1200000 đồng."
    assert "28/10/2026" in validator.validate("Hạn đăng ký là 28/10/2026, lúc 9:00.")
    for bad in ["Phí hội viên là 1300000 đồng.", "Hạn đăng ký là 29/10/2026.", "Tối đa 19 doanh nghiệp.", "Hạn đăng ký là 28/10/2026 [2]."]:
        with pytest.raises(ExecutionError):
            validator.validate(bad)


async def test_large_library_cache_reads_document_rows_and_preserves_scope_and_chunk_hash():
    captured = []
    class Session:
        async def execute(self, query):
            captured.append(query.compile(dialect=postgresql.dialect()))
            rows = [dict(document_id=str(index),chunk_count=300,chunks_hash=str(index)) for index in range(50)]
            return SimpleNamespace(mappings=lambda:SimpleNamespace(all=lambda:rows))
    tenant = uuid4()
    manifest = await context_manifest(Session(), tenant, ("ASSOCIATION_DOCUMENT",), None, document_level=True)
    assert len(manifest) == 50 and sum(int(row["chunk_count"]) for row in manifest) == 15000
    sql = str(captured[0])
    assert "string_agg" in sql and "GROUP BY" in sql and "ORDER BY" in sql
    assert tenant in captured[0].params.values()


async def test_evidence_only_followup_is_appended_atomically_without_model_tokens(monkeypatch):
    from app.services import conversations
    from app.services.assistant_cache import CachedAnswer
    from app.models import AiConversationMessage, AiExecution
    from app.prompts.registry import PROMPTS
    added, gates = [], []
    conversation = SimpleNamespace(id=uuid4(), updated_at=None)
    class Session:
        async def scalar(self, statement):
            return 4
        async def flush(self):
            pass
        def add(self, row):
            added.append(row)
    class Sessions:
        @asynccontextmanager
        async def begin(self):
            yield Session()
    async def lock(session, tenant):
        gates.append("lock")
    async def entitlement(session, tenant):
        gates.append("entitlement")
    service = conversations.ConversationService(SimpleNamespace(sessions=Sessions()), settings())
    async def owned(session, identity, tenant, subject, actor, **options):
        assert options["row_lock"] and subject == "company-service" and actor == "owner"
        gates.append("ownership")
        return conversation
    monkeypatch.setattr(conversations, "lock_tenant", lock)
    monkeypatch.setattr(conversations, "require_entitlement", entitlement)
    monkeypatch.setattr(service, "owned", owned)
    request = SimpleNamespace(tenant_id=uuid4(), conversation_id=conversation.id, external_actor_id="owner",
        correlation_id="test", idempotency_key="turn-three")
    cached = CachedAnswer("Phí hội viên là 1.200.000 đồng.", (), "context", 1)
    result = await service.reuse(request, "company-service", "Phí bao nhiêu?", PROMPTS["assistant.grounded.v5"], "fingerprint", cached, expected_count=4)
    assert gates == ["lock", "entitlement", "ownership"]
    execution = next(row for row in added if isinstance(row, AiExecution))
    rows = [row for row in added if isinstance(row, AiConversationMessage)]
    assert [row.sequence_number for row in rows] == [5, 6]
    assert [row.role for row in rows] == ["USER", "ASSISTANT"]
    assert rows[0].execution_id == rows[1].execution_id == execution.id
    added.clear()
    assert await service.reuse(request, "company-service", "x", PROMPTS["assistant.grounded.v5"], "fingerprint", cached, expected_count=2) is None
    assert added == []  # another turn landed first; no partial pair


async def test_association_search_fuses_ranks_and_never_indexes_chunks_in_a_question(monkeypatch):
    from app.services import hybrid_context_retriever as hybrid
    from app.schemas.context import ContextHit, RetrievalRequest
    from app.services.retrieval_ranking import fuse_hits
    policy = settings().model_copy(update={"association_document_source_type": "ASSOCIATION_DOCUMENT"})
    first = ContextHit(uuid4(),uuid4(),uuid4(),"ASSOCIATION_DOCUMENT","tenant","doc","1",None,0,"Phí hội viên 2026","hash",.9)
    second = replace(first, chunk_id=uuid4(), content="Hạn đăng ký năm 2026", score=.8)
    assert len(fuse_hits((first, replace(second, content=first.content)), (), 5)) == 1
    calls = []
    class Session:
        async def execute(self, statement):
            semantic = "<=>" in str(statement.compile(dialect=postgresql.dialect()))
            rows = (second, first) if semantic else (first, second)
            return SimpleNamespace(mappings=lambda:SimpleNamespace(all=lambda:[row.__dict__ for row in rows]))
    class Sessions:
        @asynccontextmanager
        async def __call__(self):
            yield Session()
    async def embed(tenant, texts, **kwargs):
        calls.append(texts)
        return uuid4(), "model-identity", [[1., 0.]]
    monkeypatch.setattr(hybrid,"create_embedding_service",lambda *a:SimpleNamespace(embed_with_model=embed))
    request = RetrievalRequest(tenant_id=uuid4(), query="Phí hội viên năm 2026?", source_types=("ASSOCIATION_DOCUMENT",), top_k=2)
    result = await hybrid.HybridContextRetriever(SimpleNamespace(sessions=Sessions()), policy).retrieve(request)
    assert len(result) == 2 and calls == [[request.query]]


def test_association_chunks_follow_document_structure_and_carry_their_path():
    from app.services.context_chunker import chunk_structured
    text = ("QUY CHẾ HỘI VIÊN\nChương I\nQUY ĐỊNH CHUNG\nĐiều 1. Phạm vi điều chỉnh\nÁp dụng cho mọi hội viên.\n"
            "Điều 2. Đối tượng\n1. Doanh nghiệp đăng ký hợp pháp.\n2. Doanh nghiệp tán thành điều lệ.\n"
            "Chương II\nPHÍ HỘI VIÊN\nĐiều 5. Mức phí\n" + "Hội viên nộp 1.200.000 đồng trước ngày 31/3 hằng năm. " * 40)
    chunks = chunk_structured(text, "Quy chế hội viên 2026", settings())
    heads = [chunk.content.split("\n", 1)[0] for chunk in chunks]
    assert heads[0] == "[Quy chế hội viên 2026 › Chương I. QUY ĐỊNH CHUNG › Điều 1. Phạm vi điều chỉnh]"
    # Numbered items of an article stay in that article; an article never shares a chunk with the next one.
    assert "1. Doanh nghiệp đăng ký hợp pháp.\n2. Doanh nghiệp tán thành điều lệ." in chunks[1].content
    assert not any("Điều 1" in head and "Điều 2" in chunk.content for head, chunk in zip(heads, chunks))
    long = [chunk for head, chunk in zip(heads, chunks) if "Điều 5" in head]
    assert len(long) >= 2 and all(len(chunk.content) <= settings().context_chunk_size_chars for chunk in long)


def test_association_keyword_search_matches_word_pairs_and_keeps_numbers():
    from app.services.postgres_context_retriever import lexical_expression
    assert lexical_expression("Phí hội viên năm 2026 là bao nhiêu?") == "phí <-> hội | hội <-> viên | viên <-> năm | năm <-> 2026 | 2026"
    assert lexical_expression("Điều lệ") == "điều <-> lệ"
    assert lexical_expression("phí?") == "phí"
    assert lexical_expression("bao nhiêu?") == ""


def test_short_or_referring_followups_search_with_the_previous_question():
    history = [SimpleNamespace(role="ASSISTANT", content="Gói tiêu chuẩn 1.200.000 đồng."),
               SimpleNamespace(role="USER", content="Gói hội viên tiêu chuẩn giá bao nhiêu?")]
    for message in ("Gói kia thì sao?", "Hạn nộp?", "Còn gia hạn?"):
        query = followup_query(message, history)
        assert "Gói hội viên tiêu chuẩn" in query and "1.200.000" not in query
    standalone = "Thủ tục gia nhập hiệp hội gồm những giấy tờ gì?"
    assert followup_query(standalone, history) == standalone


def test_new_topics_are_searched_alone_and_subjectless_followups_keep_the_previous_question():
    fees = [SimpleNamespace(role="ASSISTANT", content="Hội phí 1.200.000 đồng."),
            SimpleNamespace(role="USER", content="Hội phí năm 2026 là bao nhiêu?")]
    # A question that only asks about an aspect keeps the subject of the previous question.
    assert followup_query("Hạn nộp?", fees) == "Hạn nộp?\nHội phí năm 2026 là bao nhiêu?"
    # A question naming its own subject is a new topic, even when it is short.
    for message in ("Phí sự kiện?", "Hội phí?", "Thủ tục gia nhập hiệp hội?"):
        assert followup_query(message, fees) == message


def _association_retriever(monkeypatch, rows):
    from app.services import hybrid_context_retriever as hybrid
    from app.schemas.context import RetrievalRequest
    calls, statements = [], []
    class Session:
        async def execute(self, statement):
            statements.append(str(statement.compile(dialect=postgresql.dialect())))
            return SimpleNamespace(mappings=lambda: SimpleNamespace(all=lambda: [row.__dict__ for row in rows]))
    class Sessions:
        @asynccontextmanager
        async def __call__(self):
            yield Session()
    async def embed(tenant, texts, **kwargs):
        calls.append(texts)
        return uuid4(), "model-identity", [[1., 0.]]
    monkeypatch.setattr(hybrid, "create_embedding_service", lambda *a: SimpleNamespace(embed_with_model=embed))
    policy = settings().model_copy(update={"association_document_source_type": "ASSOCIATION_DOCUMENT"})
    request = RetrievalRequest(tenant_id=uuid4(), query="Hội phí năm 2026?", source_types=("ASSOCIATION_DOCUMENT",),
                               association_document_ids=("doc",), top_k=2)
    return hybrid.HybridContextRetriever(SimpleNamespace(sessions=Sessions()), policy), request, calls, statements


async def test_without_usable_documents_no_question_embedding_is_requested(monkeypatch):
    retriever, request, calls, statements = _association_retriever(monkeypatch, rows=())
    assert await retriever.retrieve(request) == ()
    assert calls == []
    # The usability check applies the search filters: tenant, allowed documents, active and not expired.
    check = next(sql for sql in statements if "ts_rank_cd" not in sql)
    for condition in ("ai_context_sources.tenant_id", "ai_context_documents.external_document_id IN",
                      "ai_context_sources.is_active", "ai_context_documents.is_active", "ai_context_documents.expires_at"):
        assert condition in check


async def test_with_usable_documents_search_embeds_the_question_once(monkeypatch):
    from app.schemas.context import ContextHit
    hit = ContextHit(uuid4(), uuid4(), uuid4(), "ASSOCIATION_DOCUMENT", "tenant", "doc", "1", None, 0, "Hội phí 2026", "hash", .9)
    retriever, request, calls, _ = _association_retriever(monkeypatch, rows=(hit,))
    result = await retriever.retrieve(request)
    assert [item.chunk_id for item in result] == [hit.chunk_id] and calls == [[request.query]]


async def test_a_conversation_never_serves_history_to_another_association():
    from app.services import conversations
    from app.services.errors import ErrorCode
    tenant, other = uuid4(), uuid4()
    row = SimpleNamespace(id=uuid4(), is_active=True, expires_at=conversations.utc_now().replace(year=2099))
    class Session:
        async def scalar(self, statement):
            # The ownership query is bound to the tenant; history is read only after it succeeds.
            return row if tenant in statement.compile().params.values() else None
    service = conversations.ConversationService(SimpleNamespace(sessions=None), settings())
    assert await service.owned(Session(), row.id, tenant, "company-service", "owner") is row
    with pytest.raises(ExecutionError) as error:
        await service.owned(Session(), row.id, other, "company-service", "owner")
    assert error.value.code == ErrorCode.CONVERSATION_NOT_FOUND


def test_assistant_prompt_version_is_configurable_and_defaults_to_the_measured_one():
    from app.prompts.registry import PROMPTS
    assert settings().assistant_prompt_version == "v5"
    chosen = Settings(_env_file=None, AI_ASSISTANT_PROMPT_VERSION="v6").assistant_prompt_version
    assert PROMPTS["assistant.grounded." + chosen].version == "v6"
    with pytest.raises(Exception):
        Settings(_env_file=None, AI_ASSISTANT_PROMPT_VERSION="v9")
