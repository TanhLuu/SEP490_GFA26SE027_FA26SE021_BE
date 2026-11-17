"""Ephemeral owner-scoped facts supplied only by the authenticated Company service."""
from datetime import datetime, timezone
from typing import Literal
from decimal import Decimal
from uuid import UUID
from pydantic import BaseModel, ConfigDict, Field, SecretStr, field_validator


class AssistantAccountGrant(BaseModel):
    model_config = ConfigDict(extra='forbid', frozen=True, hide_input_in_errors=True)
    company_id: UUID
    ticket: SecretStr = Field(min_length=1, max_length=8192, repr=False)

    @field_validator('company_id')
    @classmethod
    def nonzero(cls, value):
        if value.int == 0:
            raise ValueError('Company must be scoped')
        return value


class AssistantPackageBenefit(BaseModel):
    model_config = ConfigDict(extra='forbid', frozen=True)
    code: str
    name: str
    unit: str
    included: bool
    limit: int | None


class AssistantPackageOffer(BaseModel):
    model_config = ConfigDict(extra='forbid', frozen=True)
    name: str
    price: Decimal = Field(ge=0)
    billing_cycle: Literal['MONTHLY', 'YEARLY']
    benefits: tuple[AssistantPackageBenefit, ...]


class AssistantAccountContext(BaseModel):
    model_config = ConfigDict(extra='forbid', frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    external_actor_id: str = Field(min_length=1, max_length=128)
    company_id: UUID
    observed_at: datetime
    membership_status: Literal['ACTIVE']
    membership_ends_at: datetime | None = None
    package_ends_at: datetime | None = None
    package_name: str | None = Field(default=None, max_length=200)
    packages: tuple[AssistantPackageOffer, ...] = ()
    # The version the member paid for; it can differ from today's offer after a rename or repricing.
    current_package: AssistantPackageOffer | None = None
    membership_fee_status: Literal['DRAFT', 'ISSUED', 'PAID', 'VOID'] | None = None

    @field_validator('observed_at', 'membership_ends_at', 'package_ends_at')
    @classmethod
    def aware(cls, value):
        if value is not None:
            if value.tzinfo is None or value.utcoffset() is None:
                raise ValueError('Timestamp must be aware')
            return value.astimezone(timezone.utc)
        return value
