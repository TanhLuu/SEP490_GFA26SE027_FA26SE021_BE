from dataclasses import dataclass, field
from typing import Protocol

from pydantic import SecretStr

from app.schemas.execution import Message
from app.services.model_selector import SelectedModel


@dataclass(frozen=True)
class ProviderCompletion:
    content: str = field(repr=False)
    input_tokens: int | None = None
    output_tokens: int | None = None
    total_tokens: int | None = None


class ProviderTransport(Protocol):
    async def complete(self, selection: SelectedModel, messages: tuple[Message, ...], secret: SecretStr | None,
                       *, response_schema: dict | None = None) -> ProviderCompletion: ...
