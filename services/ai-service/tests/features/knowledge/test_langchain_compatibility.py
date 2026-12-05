import json
from uuid import uuid4

import httpx
import langchain_openai
import pytest

from app.core.config import Settings
from app.features.execution.langchain_adapters import LangChainOpenAiTransport, chunk_structured_langchain
from app.features.execution.schemas import Message
from app.providers.model_selector import SelectedModel
from app.providers.capacity import ProviderCapacity


def chat_transport():
    capacity = ProviderCapacity()
    capacity.configure(1)
    return LangChainOpenAiTransport(Settings.model_construct(provider_timeout_seconds=5), capacity)


@pytest.mark.asyncio
@pytest.mark.parametrize("structured", [False, True])
async def test_chat_completion_contract_is_preserved(monkeypatch, structured):
    requests = []
    answer = '{"answer":"Hội viên"}' if structured else "Xin chào hội viên"

    def handle(request):
        requests.append((request.url.path, json.loads(request.content)))
        return httpx.Response(200, json={
            "id": "chat-test", "object": "chat.completion", "created": 1, "model": "test-chat",
            "choices": [{"index": 0, "message": {"role": "assistant", "content": answer}, "finish_reason": "stop"}],
        })

    original = langchain_openai.ChatOpenAI
    async with httpx.AsyncClient(transport=httpx.MockTransport(handle), trust_env=False) as client:
        monkeypatch.setattr(langchain_openai, "ChatOpenAI", lambda **kwargs: original(http_async_client=client, **kwargs))
        transport = chat_transport()
        selection = SelectedModel(uuid4(), uuid4(), "test-chat", "https://provider.invalid", 128)
        schema = {"type": "object", "properties": {"answer": {"type": "string"}}, "required": ["answer"], "additionalProperties": False}
        result = await transport.complete(selection, (Message(role="user", content="Thông tin hội viên?"),),
                                          response_schema=schema if structured else None)

    assert result.content == answer
    assert result.finish_reason == "stop"
    path, body = requests[0]
    assert path == "/v1/chat/completions"
    assert body["model"] == "test-chat"
    assert body["max_tokens"] == 128
    assert body["messages"][0]["content"] == "Thông tin hội viên?"
    if structured:
        assert body["response_format"]["json_schema"]["schema"] == schema


@pytest.mark.asyncio
async def test_streaming_preserves_vietnamese_text_and_final_answer(monkeypatch):
    def handle(request):
        assert request.url.path == "/v1/chat/completions"
        assert json.loads(request.content)["stream"] is True
        events = []
        for content, reason in [("Xin ", None), ("chào", None), (None, "stop")]:
            events.append("data: " + json.dumps({
                "id": "chat-stream", "object": "chat.completion.chunk", "created": 1, "model": "test-chat",
                "choices": [{"index": 0, "delta": {"content": content} if content else {}, "finish_reason": reason}],
            }) + "\n\n")
        return httpx.Response(200, headers={"content-type": "text/event-stream"}, text="".join(events) + "data: [DONE]\n\n")

    pieces = []

    async def delta(text):
        pieces.append(text)

    original = langchain_openai.ChatOpenAI
    async with httpx.AsyncClient(transport=httpx.MockTransport(handle), trust_env=False) as client:
        monkeypatch.setattr(langchain_openai, "ChatOpenAI", lambda **kwargs: original(http_async_client=client, **kwargs))
        transport = chat_transport()
        result = await transport.complete(
            SelectedModel(uuid4(), uuid4(), "test-chat", "https://provider.invalid", 128),
            (Message(role="user", content="Xin chào"),), on_delta=delta)

    assert "".join(pieces) == "Xin chào"
    assert result.content == "Xin chào"
    assert result.finish_reason == "stop"


def test_document_splitter_preserves_vietnamese_content():
    settings = Settings.model_construct(context_chunk_size_chars=800, context_chunk_overlap_chars=40)
    chunks = chunk_structured_langchain("Điều 1. Quyền hội viên\n" + "Hội viên được tham gia sự kiện. " * 80, "Quy chế", settings)
    assert len(chunks) > 1
    assert all("Hội viên" in chunk.content for chunk in chunks)
    assert all(len(chunk.content) <= 800 for chunk in chunks)
