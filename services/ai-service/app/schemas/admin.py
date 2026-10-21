"""Operational metadata only; no caller credentials or user-role assertions."""
from typing import Annotated, Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, SecretStr, field_validator, model_validator

PositiveInt = Annotated[int, Field(strict=True, ge=1, le=2147483647)]
Code = Annotated[str, Field(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")]


class AdminBody(BaseModel):
    model_config = ConfigDict(extra="forbid", hide_input_in_errors=True)

    @field_validator("*", mode="after")
    @classmethod
    def safe_text(cls, value):
        if isinstance(value, str) and (not value.strip() or any(ord(c) < 32 or ord(c) == 127 for c in value)):
            raise ValueError("Invalid metadata")
        return value


class TokenResetBody(AdminBody):
    request_id: UUID
    actor_account_id: UUID
    tenant_id: UUID | None = None
    period_kind: Literal['DAILY', 'MONTHLY', 'BOTH']

    @field_validator('request_id', 'actor_account_id', 'tenant_id')
    @classmethod
    def nonempty_id(cls, value):
        if value is not None and value.int == 0:
            raise ValueError('Empty identity')
        return value


class ProviderBody(AdminBody):
    display_name: str = Field(min_length=1, max_length=128)
    provider_kind: Literal["LOCAL", "REMOTE"]
    adapter_type: str = Field(default="OPENAI_COMPATIBLE", min_length=1, max_length=32, pattern=r"^[A-Z0-9_]+$")
    base_url: str = Field(min_length=1, max_length=512, repr=False)
    # Write-only: null keeps the stored key; it is sealed and never returned.
    api_key: SecretStr | None = Field(default=None, repr=False)
    clear_api_key: bool = Field(default=False, strict=True)
    is_enabled: bool = Field(strict=True)

    @field_validator("adapter_type", mode="after")
    @classmethod
    def supported_adapter(cls, value):
        from app.providers.registry import is_supported
        if not is_supported(value):
            raise ValueError("Unsupported adapter")
        return value

    @field_validator("api_key", mode="after")
    @classmethod
    def safe_key(cls, value):
        from app.services.provider_credentials import MAX_API_KEY_CHARS
        if value is not None:
            text = value.get_secret_value()
            if not text.strip() or len(text) > MAX_API_KEY_CHARS or any(ord(c) < 32 or ord(c) == 127 for c in text):
                raise ValueError("Invalid API key")
        return value

    @model_validator(mode="after")
    def one_key_change(self):
        if self.api_key is not None and self.clear_api_key:
            raise ValueError("Provide a new API key or clear it, not both")
        return self


class ModelBody(AdminBody):
    # Model codes are provider-scoped in the published schema. The explicit
    # provider_code disambiguates the path without changing that identity rule.
    provider_code: Code
    display_name: str = Field(min_length=1, max_length=128)
    provider_model_name: str = Field(min_length=1, max_length=128)
    model_kind: Literal["CHAT", "EMBEDDING"]
    context_window: PositiveInt | None = None
    max_output_tokens: PositiveInt | None = None
    is_enabled: bool = Field(strict=True)

    @model_validator(mode="after")
    def output_fits(self):
        if self.context_window is not None and self.max_output_tokens is not None and self.max_output_tokens > self.context_window:
            raise ValueError("Output limit exceeds context window")
        return self


class ModelConnectionBody(AdminBody):
    provider_code: Code
