from dataclasses import dataclass, field
from typing import Awaitable, Callable, Protocol

from pydantic import SecretStr

from app.schemas.execution import Message
from app.services.model_selector import SelectedModel


@dataclass(frozen=True)
class ProviderCompletion:
    content: str = field(repr=False)
    input_tokens: int | None = None
    output_tokens: int | None = None
    total_tokens: int | None = None
    finish_reason: str | None = None


@dataclass(frozen=True)
class AdapterDescriptor:
    """Public, credential-free description of one provider protocol."""
    code: str
    display_name: str
    default_base_url: str | None
    requires_api_key: bool
    supports_structured_output: bool
    supports_model_list: bool
    supports_embeddings: bool = False


@dataclass(frozen=True)
class ConnectionProbe:
    """Allowlisted connection outcome; never carries provider text."""
    code: str
    model_available: bool | None = None
    models: tuple[str, ...] = ()

    @property
    def success(self) -> bool:
        return self.code == "AI_CONNECTION_OK"


# Receives each piece of generated text as the provider streams it. Pieces are raw, unvalidated model output:
# the final ProviderCompletion still goes through the usual validation before anything is persisted.
DeltaSink = Callable[[str], Awaitable[None]]


class ProviderTransport(Protocol):
    async def complete(self, selection: SelectedModel, messages: tuple[Message, ...], secret: SecretStr | None,
                       *, response_schema: dict | None = None, on_delta: DeltaSink | None = None) -> ProviderCompletion: ...


class ProviderAdapter(ProviderTransport, Protocol):
    descriptor: AdapterDescriptor

    async def probe(self, base_url: str, secret: SecretStr | None, model_name: str | None) -> ConnectionProbe: ...
