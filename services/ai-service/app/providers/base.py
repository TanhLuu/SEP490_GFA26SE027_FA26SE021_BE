from dataclasses import dataclass, field
from typing import Awaitable, Callable


@dataclass(frozen=True)
class ProviderCompletion:
    content: str = field(repr=False)
    finish_reason: str | None = None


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
