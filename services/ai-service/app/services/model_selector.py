import ipaddress
from dataclasses import dataclass, field
from typing import Protocol
from urllib.parse import urlsplit
from uuid import UUID

from sqlalchemy import select

from app.db.session import Database
from app.models import AiModel, AiProvider
from app.schemas.execution import ExecutionRequest
from app.services.secret_resolver import EnvironmentSecretResolver
from app.services.errors import ErrorCode, ExecutionError


class ModelRepository(Protocol):
    async def model(self, model_id: UUID) -> AiModel | None: ...
    async def provider(self, provider_id: UUID) -> AiProvider | None: ...
    async def policy_model(self, provider_code: str, model_code: str): ...


class PostgresModelRepository:
    def __init__(self, database: Database):
        self.database = database

    async def model(self, model_id: UUID) -> AiModel | None:
        async with self.database.sessions() as session:
            return await session.get(AiModel, model_id)

    async def provider(self, provider_id: UUID) -> AiProvider | None:
        async with self.database.sessions() as session:
            return await session.get(AiProvider, provider_id)

    async def policy_model(self, provider_code: str, model_code: str):
        async with self.database.sessions() as session:
            row = (await session.execute(select(AiModel, AiProvider).join(AiProvider, AiModel.provider_id == AiProvider.id).where(
                AiProvider.code == provider_code, AiModel.code == model_code))).first()
            return row if row else (None, None)


@dataclass(frozen=True)
class SelectedModel:
    provider_id: UUID
    model_id: UUID
    provider_model_name: str
    base_url: str = field(repr=False)
    secret_reference: str | None = field(repr=False)
    max_output_tokens: int | None
    provider_code: str | None = None
    model_code: str | None = None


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

    async def select(self, request: ExecutionRequest, *, ai_models: list[dict] | None = None,
                     excluded: set[tuple[str, str]] | None = None, max_output_tokens: int | None = None) -> SelectedModel:
        if ai_models is not None:
            for entry in ai_models:
                if (entry["provider_code"], entry["model_code"]) in (excluded or set()):
                    continue
                model, provider = await self.repository.policy_model(entry["provider_code"], entry["model_code"])
                if model is None or provider is None or not model.is_enabled or model.model_kind != "CHAT" or not provider.is_enabled or provider.adapter_type != "OPENAI_COMPATIBLE":
                    continue
                try:
                    base_url = validate_base_url(provider.base_url, provider.provider_kind, self.environment)
                    EnvironmentSecretResolver().resolve(provider.secret_reference)
                except ExecutionError:
                    continue
                limits = [v for v in (max_output_tokens, model.max_output_tokens, request.requested_max_output_tokens) if v is not None]
                return SelectedModel(provider.id, model.id, model.provider_model_name, base_url, provider.secret_reference,
                                     min(limits) if limits else None, provider.code, model.code)
            raise ExecutionError(ErrorCode.MODEL_NOT_CONFIGURED)
        raise ExecutionError(ErrorCode.MODEL_NOT_CONFIGURED)
