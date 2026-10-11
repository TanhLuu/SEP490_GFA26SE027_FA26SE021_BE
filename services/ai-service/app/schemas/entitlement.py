from datetime import datetime, timezone
from typing import Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, StrictBool, field_validator, model_validator


class PlanModelReference(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    provider_code: str = Field(pattern=r"^[A-Za-z0-9._:-]{1,64}$")
    model_code: str = Field(pattern=r"^[A-Za-z0-9._:-]{1,64}$")


class PackageTokenPolicy(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    max_output_tokens: int | None = Field(default=None, ge=0, le=2147483647, strict=True)
    daily_total_token_budget: int | None = Field(default=None, ge=0, le=9007199254740991, strict=True)
    monthly_total_token_budget: int | None = Field(default=None, ge=0, le=9007199254740991, strict=True)


class EntitlementSnapshot(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    capability_code: Literal["AI_ACCESS"]
    is_entitled: StrictBool
    effective_from: datetime | None = None
    effective_until: datetime | None = None
    source_subscription_id: UUID | None = None
    source_plan_version_id: UUID | None = None
    source_revision: int = Field(gt=0, le=9223372036854775807, strict=True)
    ai_models: list[PlanModelReference] | None = Field(default=None, max_length=8)
    ai_token_policy: PackageTokenPolicy | None = None
    source_evaluated_at: datetime

    @field_validator("tenant_id", "source_subscription_id", "source_plan_version_id")
    @classmethod
    def nonzero(cls, value):
        if value is not None and value.int == 0:
            raise ValueError("Invalid identity")
        return value

    @field_validator("effective_from", "effective_until", "source_evaluated_at")
    @classmethod
    def utc(cls, value):
        if value is not None:
            if value.tzinfo is None or value.utcoffset() is None:
                raise ValueError("Timezone required")
            return value.astimezone(timezone.utc)
        return value

    @model_validator(mode="after")
    def window(self):
        if self.effective_from and self.effective_until and self.effective_until <= self.effective_from:
            raise ValueError("Invalid window")
        if self.is_entitled and (self.effective_until is None or self.source_subscription_id is None or self.source_plan_version_id is None):
            raise ValueError("An allowance requires finite validity and source identities")
        if self.effective_until and (self.effective_until - self.source_evaluated_at).total_seconds() > 3600:
            raise ValueError("Validity exceeds integration lease")
        if self.ai_models is not None and len({(m.provider_code, m.model_code) for m in self.ai_models}) != len(self.ai_models):
            raise ValueError("Duplicate model reference")
        return self
