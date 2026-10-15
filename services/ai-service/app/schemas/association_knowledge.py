"""Signed Platform public-profile projection contract, not an end-user DTO."""
from uuid import UUID
from pydantic import BaseModel, ConfigDict, Field, field_validator


class AssociationProfile(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    tenant_version: int = Field(ge=0, le=9223372036854775807, strict=True)
    profile_version: int = Field(ge=0, le=9223372036854775807, strict=True)
    eligible: bool = Field(strict=True)
    display_name: str = Field(min_length=1, max_length=255)
    description: str | None = Field(default=None, max_length=10000)
    website_url: str | None = Field(default=None, max_length=500)


    @field_validator("tenant_id")
    @classmethod
    def valid_tenant(cls, value):
        if value.int == 0:
            raise ValueError("Tenant identity must be nonzero")
        return value
