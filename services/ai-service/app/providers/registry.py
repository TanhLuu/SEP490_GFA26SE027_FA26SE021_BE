"""Provider protocols available to administrators. Adding a protocol means adding
one adapter class here; Platform and Web read the list from the admin API."""
from dataclasses import asdict

from app.core.config import Settings
from app.providers.anthropic_messages import AnthropicMessagesTransport
from app.providers.base import AdapterDescriptor, ProviderAdapter
from app.providers.capacity import ProviderCapacity
from app.providers.openai_compatible import OpenAiCompatibleTransport
from app.services.errors import ErrorCode, ExecutionError

ADAPTER_TYPES = (OpenAiCompatibleTransport, AnthropicMessagesTransport)
_DESCRIPTORS: dict[str, AdapterDescriptor] = {adapter.descriptor.code: adapter.descriptor for adapter in ADAPTER_TYPES}


def is_supported(code: str | None) -> bool:
    return code in _DESCRIPTORS


def descriptor(code: str) -> AdapterDescriptor:
    try:
        return _DESCRIPTORS[code]
    except KeyError:
        raise ExecutionError(ErrorCode.UNSUPPORTED_ADAPTER) from None


def list_descriptors() -> list[dict]:
    return [asdict(item) for item in _DESCRIPTORS.values()]


class AdapterRegistry:
    def __init__(self, settings: Settings, capacity: ProviderCapacity | None = None):
        capacity = capacity or ProviderCapacity(settings)
        self._adapters: dict[str, ProviderAdapter] = {
            adapter.descriptor.code: adapter(settings, capacity) for adapter in ADAPTER_TYPES
        }
        if settings.chat_engine == "langchain":
            # Same protocol code: chat goes through LangChain, embeddings/structured output stay native.
            from app.services.langchain_adapters import LangChainOpenAiTransport
            self._adapters[OpenAiCompatibleTransport.descriptor.code] = LangChainOpenAiTransport(settings, capacity)

    def get(self, code: str) -> ProviderAdapter:
        try:
            return self._adapters[code]
        except KeyError:
            raise ExecutionError(ErrorCode.UNSUPPORTED_ADAPTER) from None
