from dataclasses import dataclass
from uuid import UUID

from app.schemas.admin import ModelBody, ProviderBody, TenantConfigurationBody


@dataclass(frozen=True, slots=True)
class PutProviderCommand:
    code: str
    body: ProviderBody


@dataclass(frozen=True, slots=True)
class PutModelCommand:
    code: str
    body: ModelBody


@dataclass(frozen=True, slots=True)
class ConfigureTenantCommand:
    tenant_id: UUID
    body: TenantConfigurationBody
