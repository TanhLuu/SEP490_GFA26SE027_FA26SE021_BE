"""Minimized Company-owned snapshot; no financial, contact or identity data."""
from typing import Annotated
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, model_validator

Label = Annotated[str, Field(min_length=1, max_length=160)]


class CompanyMembershipSnapshot(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    company_id: UUID
    membership_id: UUID
    company_version: int = Field(ge=0, le=9223372036854775807, strict=True)
    membership_version: int = Field(ge=0, le=9223372036854775807, strict=True)
    eligible: bool = Field(strict=True)
    display_name: str | None = Field(default=None, max_length=255)
    description: str | None = Field(default=None, max_length=4000, repr=False)
    industries: list[Label] = Field(default_factory=list, max_length=20)
    capabilities: list[Label] = Field(default_factory=list, max_length=20)
    products: list[Label] = Field(default_factory=list, max_length=20)

    @model_validator(mode="after")
    def safe_snapshot(self):
        if not all(x.int for x in (self.tenant_id, self.company_id, self.membership_id)):
            raise ValueError("Invalid identity")
        if not self.eligible and any((self.display_name, self.description, self.industries, self.capabilities, self.products)):
            raise ValueError("Inactive snapshots contain identity/version only")
        return self
