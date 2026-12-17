import hashlib
import json
from dataclasses import dataclass, field
from typing import Protocol
from urllib.parse import urlsplit
from uuid import UUID

from sqlalchemy import select
from app.models.runtime import AiRuntimeModels

from app.db.session import Database
from app.models import AiModel, AiProvider
from app.features.execution.schemas import ExecutionRequest
from app.core.errors import ErrorCode, ExecutionError


class ModelRepository(Protocol):
    async def runtime_models(self): ...
    async def configured_models(self, kind: str): ...


class PostgresModelRepository:
    def __init__(self, database: Database):
        self.database = database

    async def runtime_models(self):
        async with self.database.sessions() as session:
            return await runtime_models(session)

    async def configured_models(self, kind: str):
        async with self.database.sessions() as session:
            return (await session.execute(select(AiModel, AiProvider).join(AiProvider, AiModel.provider_id == AiProvider.id).where(
                AiModel.model_kind == kind, AiModel.is_enabled.is_(True), AiProvider.is_enabled.is_(True))
                .order_by(AiProvider.code, AiModel.code))).all()


@dataclass(frozen=True)
class SelectedModel:
    provider_id: UUID
    model_id: UUID
    provider_model_name: str
    base_url: str = field(repr=False)
    max_output_tokens: int | None
    provider_code: str | None = None
    model_code: str | None = None
    model_kind: str = "CHAT"
    temperature: float | None = None
    context_window: int | None = None
    server_slots: int | None = None  # physical capacity configured on the provider, used by model admission


def embedding_identity(selection: SelectedModel) -> str:
    """Identity stored with every document vector; unchanged from earlier releases so stored vectors stay usable."""
    return hashlib.sha256(json.dumps({"model": str(selection.model_id), "provider": str(selection.provider_id),
        "name": selection.provider_model_name, "endpoint": selection.base_url, "adapter": "OPENAI_COMPATIBLE"},
        sort_keys=True).encode()).hexdigest()


def validate_base_url(value: str | None) -> str:
    try:
        if not value or any(char.isspace() or ord(char) < 32 for char in value):
            raise ValueError
        parsed = urlsplit(value)
        if parsed.scheme not in {"http", "https"} or not parsed.hostname or parsed.username is not None or parsed.password is not None or parsed.query or parsed.fragment:
            raise ValueError
        if parsed.port is not None and not 1 <= parsed.port <= 65535:
            raise ValueError
        return value.rstrip("/")
    except (ValueError, TypeError):
        raise ExecutionError(ErrorCode.CONFIGURATION_INVALID) from None


class ModelSelector:
    def __init__(self, repository: ModelRepository, settings=None):
        self.repository, self.settings = repository, settings

    async def select(self, request: ExecutionRequest) -> SelectedModel:
        # Packages authorize a capability and its allowance, never a physical server/model.
        kind = 'EMBEDDING' if request.capability == 'embedding.generate' else 'CHAT'
        references = getattr(self.settings, 'runtime_selection_override', None)
        if references is None:
            reader = getattr(self.repository, 'runtime_models', None)
            references = await reader() if reader else None
        model, provider = choose_model(await self.repository.configured_models(kind), kind, self.settings, references)
        base_url = validate_base_url(provider.base_url)
        limits = [v for v in (model.max_output_tokens, request.requested_max_output_tokens) if v is not None]
        maximum = getattr(self.settings, 'model_context_window_max', 8192)
        return SelectedModel(provider.id, model.id, model.provider_model_name, base_url,
                             min(limits) if limits else None, provider.code, model.code,
                             model_kind=kind, context_window=min(model.context_window or maximum, maximum),
                             server_slots=getattr(provider, 'max_concurrency', None) or 1)


async def runtime_models(session):
    """The shared SA selection lives in the model-pair table, never in purchased packages."""
    row = await session.get(AiRuntimeModels, 1)
    if row is None:
        return None
    result = {}
    for kind, identity in (('chat', row.chat_model_id), ('embedding', row.embedding_model_id)):
        pair = (await session.execute(select(AiModel.code, AiProvider.code).join(AiProvider,
            AiProvider.id == AiModel.provider_id).where(AiModel.id == identity))).one()
        result[kind] = {'model_code': pair[0], 'provider_code': pair[1]}
    return result


def function_chat_model(settings):
    """The dedicated chat model of the AI function running now (trusted async scope), if configured."""
    from app.features.execution.feature_scope import ANALYSIS, CHAT, MATCHING, current_feature
    field = {CHAT: 'assistant_chat_model_code', MATCHING: 'matching_chat_model_code',
             ANALYSIS: 'flag_chat_model_code'}.get(current_feature())
    value = getattr(settings, field, None) if field else None
    return value.strip() if isinstance(value, str) and value.strip() else None


def choose_model(catalog, kind, settings, references=None):
    import re
    prefix = 'runtime_embedding' if kind == 'EMBEDDING' else 'runtime_chat'
    provider_code = getattr(settings, prefix + '_provider', None)
    model_code = getattr(settings, prefix + '_model', None)
    if references is not None:
        try:
            if set(references) != {'chat', 'embedding'}:
                raise ValueError
            selected = references['embedding' if kind == 'EMBEDDING' else 'chat']
            if set(selected) != {'provider_code', 'model_code'} or any(
                    not isinstance(value, str) or not re.fullmatch(r'[A-Za-z0-9._:-]{1,64}', value)
                    for value in selected.values()):
                raise ValueError
            provider_code, model_code = selected['provider_code'], selected['model_code']
        except (KeyError, TypeError, ValueError):
            raise ExecutionError(ErrorCode.MODEL_NOT_CONFIGURED) from None
    if kind == 'CHAT':
        dedicated = function_chat_model(settings)
        if dedicated:
            # A function's own model replaces only the model; it may live on any enabled provider.
            provider_code, model_code = None, dedicated
    candidates = [(model, provider) for model, provider in catalog
        if model.model_kind == kind and model.is_enabled and provider.is_enabled
        and (not provider_code or provider.code == provider_code) and (not model_code or model.code == model_code)]
    if len(candidates) != 1:
        raise ExecutionError(ErrorCode.MODEL_NOT_CONFIGURED)
    return candidates[0]
