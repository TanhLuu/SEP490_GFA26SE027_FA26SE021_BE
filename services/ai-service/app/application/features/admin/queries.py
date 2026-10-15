from dataclasses import dataclass
from uuid import UUID


@dataclass(frozen=True, slots=True)
class ListProvidersQuery:
    pass


@dataclass(frozen=True, slots=True)
class ListModelsQuery:
    pass


@dataclass(frozen=True, slots=True)
class GetTenantModelPolicyQuery:
    tenant_id: UUID


@dataclass(frozen=True, slots=True)
class GetTokenUsageQuery:
    tenant_id: UUID


@dataclass(frozen=True, slots=True)
class GetStatisticsQuery:
    pass


@dataclass(frozen=True, slots=True)
class ListAdaptersQuery:
    pass


@dataclass(frozen=True, slots=True)
class AvailableModelsQuery:
    provider_code: str
