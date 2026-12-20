"""LangChain adapters behind the existing interfaces (I2), selected by configuration:

- ``AI_CONTEXT_SPLITTER=langchain``: association documents keep the same Phần/Chương/Mục/Điều sections and path prefix
  (``structured_sections``); LangChain's ``RecursiveCharacterTextSplitter`` splits each section's text.
- ``AI_CHAT_ENGINE=langchain``: chat completions of OpenAI-compatible providers go through LangChain's ``ChatOpenAI``.
  Chat JSON schemas use the same application-owned response_format through ChatOpenAI.bind.
  Embeddings stay on the native transport.

Both keep the native guarantees: bounded sizes, no provider text in errors, the same capacity gate and timeout, and
usage accounted only when the provider reports it."""
import asyncio
import logging

from app.core.config import Settings
from app.providers.base import DeltaSink, ProviderCompletion
from app.providers.capacity import ProviderCapacity, provider_key
from app.providers.openai_compatible import OpenAiCompatibleTransport
from app.features.execution.schemas import Message
from app.features.knowledge.context_chunker import Chunk, make_chunk, structured_sections
from app.core.errors import ErrorCode, ExecutionError
from app.providers.model_selector import SelectedModel


def chunk_structured_langchain(normalized: str, title: str | None, settings: Settings) -> tuple[Chunk, ...]:
    from langchain_text_splitters import RecursiveCharacterTextSplitter

    size, overlap = settings.context_chunk_size_chars, settings.context_chunk_overlap_chars
    chunks: list[Chunk] = []
    for prefix, lines in structured_sections(normalized, title):
        budget = max(400, size - len(prefix))
        splitter = RecursiveCharacterTextSplitter(
            chunk_size=budget, chunk_overlap=min(overlap, budget // 2),
            # Paragraphs, then sentences (Vietnamese punctuation as in the native splitter), then words.
            separators=["\n", ". ", "; ", ": ", "? ", "! ", ", ", " ", ""], keep_separator="end", strip_whitespace=True)
        for piece in splitter.split_text("\n".join(lines)):
            if piece.strip():
                make_chunk(prefix + piece, chunks)
    return tuple(chunks)


_FINISH = {"stop", "length", "content_filter", "tool_calls"}


class LangChainOpenAiTransport:
    """OpenAI-compatible chat through LangChain's ChatOpenAI; same contract as OpenAiCompatibleTransport."""

    def __init__(self, settings: Settings, capacity: ProviderCapacity | None = None, *, http_transport=None):
        self.native = OpenAiCompatibleTransport(settings, capacity, http_transport=http_transport)
        self.capacity, self.timeout = self.native.capacity, self.native.timeout

    async def probe(self, base_url: str, model_name: str | None):
        return await self.native.probe(base_url, model_name)

    async def complete(self, selection: SelectedModel, messages: tuple[Message, ...],
                       *, response_schema: dict | None = None, on_delta: DeltaSink | None = None) -> ProviderCompletion:
        if selection.model_kind == "EMBEDDING":
            return await self.native.complete(selection, messages, response_schema=response_schema, on_delta=on_delta)
        import openai
        from langchain_core.messages import AIMessage, HumanMessage, SystemMessage
        from langchain_openai import ChatOpenAI

        root = selection.base_url.rstrip("/")
        llm = ChatOpenAI(model=selection.provider_model_name, base_url=root if root.endswith("/v1") else root + "/v1",
                         # ChatOpenAI requires a value; self-hosted servers ignore it.
                         api_key="self-hosted",
                         temperature=selection.temperature, timeout=self.timeout, max_retries=0, stream_usage=False,
                         use_responses_api=False, output_version="v0",
                         # OpenAI-compatible servers (Ollama included) read max_tokens; newer LangChain sends
                         # max_completion_tokens instead, so the native field is sent explicitly.
                         extra_body={"max_tokens": selection.max_output_tokens} if selection.max_output_tokens is not None else None)
        if response_schema is not None:
            llm = llm.bind(response_format={"type": "json_schema", "json_schema": {
                "name": "application_response", "strict": True, "schema": response_schema,
            }})
        kinds = {"system": SystemMessage, "user": HumanMessage, "assistant": AIMessage}
        chat = [kinds.get(message.role, HumanMessage)(content=message.content) for message in messages]
        try:
            async with self.capacity.hold(provider_key(selection), selection.server_slots,
                                          model=selection.provider_model_name), asyncio.timeout(self.timeout):
                if on_delta is not None and response_schema is None:
                    result, size = None, 0
                    async for piece in llm.astream(chat):
                        text = piece.content if isinstance(piece.content, str) else ""
                        size += len(text)
                        if size > 4 * 1048576:
                            raise ExecutionError(ErrorCode.INVALID_RESPONSE)
                        if text:
                            await on_delta(text)
                        result = piece if result is None else result + piece
                else:
                    result = await llm.ainvoke(chat)
        except ExecutionError:
            raise
        except (openai.APITimeoutError, TimeoutError) as error:
            logging.getLogger(__name__).warning('ai_provider_timeout stage=CHAT_DEADLINE operation=chat')
            import httpx
            raise ExecutionError(ErrorCode.TIMEOUT,
                provider_retryable=isinstance(error.__cause__, (httpx.ConnectTimeout, httpx.PoolTimeout))) from None
        except openai.APIConnectionError as error:
            import httpx
            raise ExecutionError(ErrorCode.UNAVAILABLE,
                provider_retryable=isinstance(error.__cause__, httpx.ConnectError)) from None
        except openai.APIStatusError as error:
            status = error.status_code
            raise ExecutionError(ErrorCode.REJECTED, provider_retryable=status in {408, 429} or status >= 500) from None
        except Exception:
            # No provider or library text leaves the service.
            raise ExecutionError(ErrorCode.INVALID_RESPONSE) from None
        content = result.content if result is not None and isinstance(result.content, str) else ""
        if not content.strip():
            raise ExecutionError(ErrorCode.INVALID_RESPONSE)
        reason = (getattr(result, "response_metadata", None) or {}).get("finish_reason")
        return ProviderCompletion(content, finish_reason=reason if reason in _FINISH else None)
