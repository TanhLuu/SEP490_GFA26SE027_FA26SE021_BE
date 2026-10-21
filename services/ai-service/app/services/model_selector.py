import ipaddress
from dataclasses import dataclass, field
from typing import Protocol
from urllib.parse import urlsplit
from uuid import UUID

from sqlalchemy import select

from app.db.session import Database
from app.models import AiModel, AiProvider
from app.schemas.execution import ExecutionRequest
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
    # Sealed provider key (ciphertext only); resolved by ProviderCredentials per call.
    credential_ciphertext: bytes | None = field(repr=False)
    max_output_tokens: int | None
    provider_code: str | None = None
    model_code: str | None = None
    credential_key_version: str | None = field(default=None, repr=False)
    adapter_type: str = "OPENAI_COMPATIBLE"
    model_kind: str = "CHAT"
    temperature: float | None = None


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
        # Local import: the registry's adapters import SelectedModel from here.
        from app.providers.registry import descriptor, is_supported
        if ai_models is not None:
            for entry in ai_models:
                if (entry["provider_code"], entry["model_code"]) in (excluded or set()):
                    continue
                model, provider = await self.repository.policy_model(entry["provider_code"], entry["model_code"])
                kind = "EMBEDDING" if getattr(request, "capability", None) == "embedding.generate" else "CHAT"
                if model is None or provider is None or not model.is_enabled or model.model_kind != kind or not provider.is_enabled or not is_supported(provider.adapter_type):
                    continue
                if kind == "EMBEDDING" and not descriptor(provider.adapter_type).supports_embeddings:
                    continue
                ciphertext = getattr(provider, "credential_ciphertext", None)
                key_version = getattr(provider, "credential_key_version", None)
                # A missing required key skips the candidate; an unreadable stored
                # key surfaces as AI_PROVIDER_SECRET_UNAVAILABLE at execution.
                if descriptor(provider.adapter_type).requires_api_key and ciphertext is None:
                    continue
                try:
                    base_url = validate_base_url(provider.base_url, provider.provider_kind, self.environment)
                except ExecutionError:
                    continue
                limits = [v for v in (max_output_tokens, model.max_output_tokens, request.requested_max_output_tokens) if v is not None]
                return SelectedModel(provider.id, model.id, model.provider_model_name, base_url, ciphertext,
                                     min(limits) if limits else None, provider.code, model.code,
                                     credential_key_version=key_version, adapter_type=provider.adapter_type, model_kind=kind)
            raise ExecutionError(ErrorCode.MODEL_NOT_CONFIGURED)
        raise ExecutionError(ErrorCode.MODEL_NOT_CONFIGURED)
