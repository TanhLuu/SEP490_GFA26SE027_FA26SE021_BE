from datetime import datetime, timezone
from typing import Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, StrictBool, field_validator, model_validator


class PackageUsageLimits(BaseModel):
    """Purchased per-association limits. Absent fields keep the platform defaults, and are never stored as nulls
    (see EntitlementProjection.ingest), so packages bought before a field existed keep an identical snapshot."""
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    analyses_per_month: int | None = Field(default=None, ge=0, le=9007199254740991, strict=True)



class EntitlementSnapshot(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    capability_code: Literal["AI_ACCESS", "B2B_NETWORKING", "ADVANCED_ANALYTICS"]
    is_entitled: StrictBool
    effective_from: datetime | None = None
    effective_until: datetime | None = None
    source_subscription_id: UUID | None = None
    source_plan_version_id: UUID | None = None
    source_revision: int = Field(gt=0, le=9223372036854775807, strict=True)
    ai_usage_limits: PackageUsageLimits | None = None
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
        return self
