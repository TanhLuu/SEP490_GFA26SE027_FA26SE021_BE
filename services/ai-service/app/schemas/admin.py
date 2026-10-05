"""Operational metadata only; no caller credentials or user-role assertions."""
from typing import Annotated, Literal

from pydantic import BaseModel, ConfigDict, Field, field_validator, model_validator

PositiveInt = Annotated[int, Field(strict=True, ge=1, le=2147483647)]
TokenBudgetValue = Annotated[int, Field(strict=True, ge=1, le=9223372036854775807)]
Code = Annotated[str, Field(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")]


class AdminBody(BaseModel):
    model_config = ConfigDict(extra="forbid", hide_input_in_errors=True)

    @field_validator("*", mode="after")
    @classmethod
    def safe_text(cls, value):
        if isinstance(value, str) and (not value.strip() or any(ord(c) < 32 or ord(c) == 127 for c in value)):
            raise ValueError("Invalid metadata")
        return value


class ProviderBody(AdminBody):
    display_name: str = Field(min_length=1, max_length=128)
    provider_kind: Literal["LOCAL", "REMOTE"]
    adapter_type: Literal["OPENAI_COMPATIBLE"] = "OPENAI_COMPATIBLE"
    base_url: str = Field(min_length=1, max_length=512, repr=False)
    secret_reference: str | None = Field(default=None, max_length=255, pattern=r"^env://[A-Za-z_][A-Za-z0-9_]{0,248}$", repr=False)
    is_enabled: bool = Field(strict=True)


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


class TenantConfigurationBody(AdminBody):
    default_provider_code: Code
    default_model_code: Code
    is_enabled: bool = Field(strict=True)
    max_output_tokens: PositiveInt | None = None
    daily_total_token_budget: TokenBudgetValue | None = None
    monthly_total_token_budget: TokenBudgetValue | None = None
