"""Strict owner-derived activity metadata; no private text fields."""
from datetime import datetime, timedelta, timezone
from decimal import Decimal
from typing import Literal
from uuid import UUID
from pydantic import BaseModel, ConfigDict, Field, StrictBool, field_validator, model_validator


class EngagementSignalInput(BaseModel):
    """One owner-measured count with the caller's policy for it. Labels are display names from Insights data."""
    model_config = ConfigDict(extra="forbid", hide_input_in_errors=True)
    code: str = Field(pattern=r"^(OWNER_SIGNED_IN|EVENTS_ATTENDED|COMMUNITY_PARTICIPATIONS|B2B_POSTS_PUBLISHED|B2B_CONNECTIONS_MADE)$")
    label: str = Field(min_length=1, max_length=80)
    value: Decimal = Field(ge=0, le=1000000, max_digits=12, decimal_places=0)
    weight: Decimal = Field(ge=0, le=100, max_digits=7, decimal_places=2)
    cap: Decimal = Field(ge=1, le=1000000, max_digits=12, decimal_places=0)
    direction: Literal["POSITIVE"]
    available: StrictBool

    @field_validator("label")
    @classmethod
    def printable(cls, value: str) -> str:
        if not value.strip() or any(ord(c) < 32 or ord(c) == 127 for c in value):
            raise ValueError("Invalid label")
        return value.strip()


class EngagementRiskV2Body(BaseModel):
    """HTTP v2 envelope for activity-v3: five owner-measured counts and applicable opportunities."""
    model_config = ConfigDict(extra="forbid", hide_input_in_errors=True)
    tenant_id: UUID
    company_id: UUID
    membership_id: UUID
    window_start: datetime
    window_end: datetime
    captured_at: datetime
    policy_version: str = Field(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")
    base_score: Decimal = Field(ge=0, le=0, max_digits=7, decimal_places=4)
    low_threshold: Decimal = Field(ge=0, le=100, max_digits=7, decimal_places=4)
    medium_threshold: Decimal = Field(ge=0, le=100, max_digits=7, decimal_places=4)
    signals: list[EngagementSignalInput] = Field(min_length=1, max_length=5)
    # Optional Company renewal facts relayed by Insights (A7). Older clients omit them.
    membership_ends_at: datetime | None = None
    membership_already_renewed: StrictBool = False

    @field_validator("tenant_id", "company_id", "membership_id")
    @classmethod
    def nonzero(cls, value):
        if value.int == 0:
            raise ValueError("Invalid identity")
        return value

    @field_validator("window_start", "window_end", "captured_at", "membership_ends_at")
    @classmethod
    def utc(cls, value):
        if value is None:
            return value
        if value.utcoffset() != timedelta(0):
            raise ValueError("UTC required")
        return value.astimezone(timezone.utc)

    @model_validator(mode="after")
    def policy(self):
        now = datetime.now(timezone.utc)
        if self.window_end - self.window_start != timedelta(days=30):
            raise ValueError("Exactly thirty days required")
        if self.window_end > now + timedelta(seconds=15) or not self.window_end <= self.captured_at <= now + timedelta(seconds=15):
            raise ValueError("Invalid owner capture time")
        if self.medium_threshold > self.low_threshold:
            raise ValueError("Medium threshold must not exceed low threshold")
        if len({s.code for s in self.signals}) != len(self.signals):
            raise ValueError("Duplicate signal")
        return self

    def fingerprint_payload(self) -> dict:
        """Renewal facts count only when the client sent them, so legacy replays keep their fingerprint."""
        omitted = {name for name in RENEWAL_FIELDS if name not in self.model_fields_set}
        return self.model_dump(mode="json", exclude=omitted)


RENEWAL_FIELDS = ("membership_ends_at", "membership_already_renewed")
