from types import SimpleNamespace
from uuid import uuid4

import pytest

from app.features.assistant.assistant_grounding import rank_passages, reuse_document_tokens, _tokens, words
from app.features.execution.embeddings import EmbeddingService
from app.features.execution.service import _topic_messages


@pytest.mark.asyncio
@pytest.mark.parametrize("query,lookup,expected", [
    ("phòng thu", True, True),
    ("phòng thu", False, False),
    ("ZX-09", True, False),
    ("Phí bảo quản thiết bị bao nhiêu?", True, False),
])
async def test_only_short_document_topics_get_qwen_instruction(query, lookup, expected):
    async def execute(request, *, document_topic=False):
        assert document_topic is expected
        assert request.messages[0].content == query
        assert _topic_messages(request.messages, "other") == request.messages
        if document_topic:
            value = _topic_messages(request.messages, "qwen3-embedding:0.6b")[0].content
            assert value.startswith("Instruct: ") and value.endswith("\nQuery: " + query)
        return SimpleNamespace(status="SUCCEEDED", model_id=uuid4(), content="[[1,0]]")

    await EmbeddingService(SimpleNamespace(execute=execute)).embed_with_model(
        uuid4(), [query], document_query=lookup)


@pytest.mark.asyncio
async def test_cancelled_read_releases_local_tokens():
    @reuse_document_tokens
    async def read():
        words("dữ liệu")
        words("dữ liệu")
        assert _tokens.get().cache_info().hits == 1
        raise RuntimeError

    with pytest.raises(RuntimeError):
        await read()
    assert _tokens.get() is None


def test_cross_language_evidence_keeps_strong_initial_rank():
    correct = SimpleNamespace(title="", content="In Altura wird das Getriebe alle 3 Monate geprüft.")
    other = SimpleNamespace(title="", content="Đội kiểm tra Altura theo dõi điện áp.")
    assert rank_passages([correct, other], "Tại Altura bao lâu kiểm tra hộp số một lần?", 1) == (correct,)
