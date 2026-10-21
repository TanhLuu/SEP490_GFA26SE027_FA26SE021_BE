from dataclasses import dataclass

from app.schemas.admin import ModelBody, ProviderBody, TokenResetBody


@dataclass(frozen=True, slots=True)
class ResetTokensCommand:
    body: TokenResetBody


@dataclass(frozen=True, slots=True)
class PutProviderCommand:
    code: str
    body: ProviderBody


@dataclass(frozen=True, slots=True)
class PutModelCommand:
    code: str
    body: ModelBody


@dataclass(frozen=True, slots=True)
class TestConnectionCommand:
    provider_code: str
    model_code: str | None = None


@dataclass(frozen=True, slots=True)
class DeleteProviderCommand:
    code: str


@dataclass(frozen=True, slots=True)
class DeleteModelCommand:
    provider_code: str
    code: str
