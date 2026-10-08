"""Strict owner-derived activity metadata; no private text fields."""
from datetime import datetime, timedelta, timezone
from uuid import UUID
from pydantic import BaseModel, ConfigDict, Field, StrictBool, field_validator, model_validator


class EngagementRiskBody(BaseModel):
    model_config = ConfigDict(extra="forbid", hide_input_in_errors=True)
    tenant_id: UUID
    company_id: UUID
    membership_id: UUID
    membership_active: StrictBool
    attended_events: int = Field(strict=True, ge=0, le=1000000)
    responded_surveys: int = Field(strict=True, ge=0, le=1000000)
    window_start: datetime
    window_end: datetime
    membership_captured_at: datetime
    activity_captured_at: datetime

    @field_validator("tenant_id", "company_id", "membership_id")
    @classmethod
    def nonzero(cls, value):
        if value.int == 0:
            raise ValueError("Invalid identity")
        return value

    @field_validator("window_start", "window_end", "membership_captured_at", "activity_captured_at")
    @classmethod
    def utc(cls, value):
        if value.utcoffset() != timedelta(0):
            raise ValueError("UTC required")
        return value.astimezone(timezone.utc)

    @model_validator(mode="after")
    def period(self):
        now = datetime.now(timezone.utc)
        if self.window_end - self.window_start != timedelta(days=30):
            raise ValueError("Exactly thirty days required")
        if self.window_end > now + timedelta(seconds=15):
            raise ValueError("Future activity window")
        if any(t < self.window_end or t > now + timedelta(seconds=15) for t in
               (self.membership_captured_at, self.activity_captured_at)):
            raise ValueError("Invalid owner capture time")
        return self
