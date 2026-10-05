import ipaddress
from dataclasses import dataclass, field
from typing import Protocol
from urllib.parse import urlsplit
from uuid import UUID

from sqlalchemy import select

from app.db.session import Database
from app.models import AiModel, AiProvider, AiTenantConfiguration
from app.schemas.execution import ExecutionRequest
from app.services.errors import ErrorCode, ExecutionError


class ModelRepository(Protocol):
    async def tenant_configuration(self, tenant_id: UUID) -> AiTenantConfiguration | None: ...
    async def model(self, model_id: UUID) -> AiModel | None: ...
    async def provider(self, provider_id: UUID) -> AiProvider | None: ...


class PostgresModelRepository:
    def __init__(self, database: Database):
        self.database = database

    async def tenant_configuration(self, tenant_id: UUID) -> AiTenantConfiguration | None:
        async with self.database.sessions() as session:
            return await session.scalar(select(AiTenantConfiguration).where(AiTenantConfiguration.tenant_id == tenant_id))

    async def model(self, model_id: UUID) -> AiModel | None:
        async with self.database.sessions() as session:
            return await session.get(AiModel, model_id)

    async def provider(self, provider_id: UUID) -> AiProvider | None:
        async with self.database.sessions() as session:
            return await session.get(AiProvider, provider_id)


@dataclass(frozen=True)
class SelectedModel:
    provider_id: UUID
    model_id: UUID
    provider_model_name: str
    base_url: str = field(repr=False)
    secret_reference: str | None = field(repr=False)
    max_output_tokens: int | None


def validate_base_url(value: str | None, provider_kind: str, environment: str) -> str:
    try:
        if not value or any(char.isspace() or ord(char) < 32 for char in value):
            raise ValueError
        parsed = urlsplit(value)
        if parsed.scheme not in {"http", "https"} or not parsed.hostname or parsed.username is not None or parsed.password is not None or parsed.query or parsed.fragment:
            raise ValueError
        if parsed.port is not None and not 1 <= parsed.port <= 65535:
            raise ValueError
        if provider_kind == "REMOTE" and parsed.scheme != "https":
            loopback = parsed.hostname.lower() == "localhost"
            try:
                loopback = loopback or ipaddress.ip_address(parsed.hostname).is_loopback
            except ValueError:
                pass
            if environment != "Test" or not loopback:
                raise ValueError
        elif provider_kind not in {"LOCAL", "REMOTE"}:
            raise ValueError
        return value.rstrip("/")
    except (ValueError, TypeError):
        raise ExecutionError(ErrorCode.CONFIGURATION_INVALID) from None


class ModelSelector:
    def __init__(self, repository: ModelRepository, environment: str):
        self.repository = repository
        self.environment = environment

    async def select(self, request: ExecutionRequest) -> SelectedModel:
        configuration = await self.repository.tenant_configuration(request.tenant_id)
        if configuration is None:
            raise ExecutionError(ErrorCode.TENANT_NOT_CONFIGURED)
        if not configuration.is_enabled:
            raise ExecutionError(ErrorCode.TENANT_DISABLED)
        if configuration.default_model_id is None:
            raise ExecutionError(ErrorCode.MODEL_NOT_CONFIGURED)
        model = await self.repository.model(configuration.default_model_id)
        if model is None:
            raise ExecutionError(ErrorCode.MODEL_NOT_CONFIGURED)
        if not model.is_enabled:
            raise ExecutionError(ErrorCode.MODEL_DISABLED)
        if model.model_kind != "CHAT":
            raise ExecutionError(ErrorCode.MODEL_UNSUPPORTED_KIND)
        provider = await self.repository.provider(model.provider_id)
        if provider is None:
            raise ExecutionError(ErrorCode.CONFIGURATION_INVALID)
        if not provider.is_enabled:
            raise ExecutionError(ErrorCode.PROVIDER_DISABLED)
        if configuration.default_provider_id is not None and configuration.default_provider_id != provider.id:
            raise ExecutionError(ErrorCode.CONFIGURATION_INVALID)
        if provider.adapter_type != "OPENAI_COMPATIBLE":
            raise ExecutionError(ErrorCode.UNSUPPORTED_ADAPTER)
        base_url = validate_base_url(provider.base_url, provider.provider_kind, self.environment)
        limits = [limit for limit in (configuration.max_output_tokens, model.max_output_tokens, request.requested_max_output_tokens) if limit is not None]
        return SelectedModel(provider.id, model.id, model.provider_model_name, base_url, provider.secret_reference, min(limits) if limits else None)
