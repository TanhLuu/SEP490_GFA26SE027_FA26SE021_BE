from sqlalchemy import exists, select
from sqlalchemy.exc import IntegrityError, SQLAlchemyError

from app.api.dependencies.service_auth import BoundaryError
from app.models import AiExecution, AiModel, AiProvider, AiTenantConfiguration
from app.services.errors import ErrorCode, ExecutionError
from app.services.model_selector import validate_base_url
from app.services.token_budget import lock_tenant


def metadata(row):
    # Explicit allowlists; never resolve environment references in admin APIs.
    fields = ("id", "code", "display_name", "provider_kind", "adapter_type", "base_url", "secret_reference", "is_enabled", "created_at", "updated_at") if isinstance(row, AiProvider) else (
        "id", "provider_id", "code", "display_name", "provider_model_name", "model_kind", "context_window", "max_output_tokens", "is_enabled", "created_at", "updated_at")
    return {key: getattr(row, key) for key in fields}


class AdminConfiguration:
    def __init__(self, database, settings):
        self.database, self.settings = database, settings

    async def list_metadata(self, model):
        try:
            async with self.database.sessions() as session:
                return [metadata(row) for row in (await session.scalars(select(model).order_by(model.code, model.id))).all()]
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None

    async def put_provider(self, code, body):
        try:
            base_url = validate_base_url(body.base_url, body.provider_kind, self.settings.environment)
        except ExecutionError:
            raise BoundaryError("AI_ADMIN_PROVIDER_CONFIGURATION_INVALID", 400) from None
        try:
            async with self.database.sessions.begin() as session:
                row = await session.scalar(select(AiProvider).where(AiProvider.code == code).with_for_update())
                if row is None:
                    row = AiProvider(code=code)
                    session.add(row)
                elif row.provider_kind != body.provider_kind or row.adapter_type != body.adapter_type:
                    if await session.scalar(select(exists().where(AiExecution.provider_id == row.id))):
                        raise BoundaryError("AI_ADMIN_HISTORICAL_IDENTITY_CONFLICT", 409)
                for key, value in body.model_dump().items():
                    setattr(row, key, base_url if key == "base_url" else value)
                await session.flush()
                return metadata(row)
        except IntegrityError:
            raise BoundaryError("AI_ADMIN_CONFIGURATION_CONFLICT", 409) from None
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None

    async def put_model(self, code, body):
        try:
            async with self.database.sessions.begin() as session:
                provider = await session.scalar(select(AiProvider).where(AiProvider.code == body.provider_code))
                if provider is None:
                    raise BoundaryError("AI_ADMIN_PROVIDER_NOT_FOUND", 404)
                row = await session.scalar(select(AiModel).where(AiModel.provider_id == provider.id, AiModel.code == code).with_for_update())
                if row is None:
                    row = AiModel(code=code, provider_id=provider.id)
                    session.add(row)
                elif row.provider_model_name != body.provider_model_name or row.model_kind != body.model_kind:
                    if await session.scalar(select(exists().where(AiExecution.model_id == row.id))):
                        raise BoundaryError("AI_ADMIN_HISTORICAL_IDENTITY_CONFLICT", 409)
                for key, value in body.model_dump(exclude={"provider_code"}).items():
                    setattr(row, key, value)
                await session.flush()
                return metadata(row)
        except IntegrityError:
            raise BoundaryError("AI_ADMIN_CONFIGURATION_CONFLICT", 409) from None
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None

    async def tenant(self, tenant_id, body=None):
        try:
            async with self.database.sessions.begin() as session:
                await lock_tenant(session, tenant_id)
                row = await session.scalar(select(AiTenantConfiguration).where(AiTenantConfiguration.tenant_id == tenant_id))
                if body is not None:
                    provider = await session.scalar(select(AiProvider).where(AiProvider.code == body.default_provider_code))
                    model = await session.scalar(select(AiModel).where(AiModel.provider_id == provider.id, AiModel.code == body.default_model_code)) if provider else None
                    if provider is None or model is None:
                        raise BoundaryError("AI_ADMIN_DEFAULTS_INVALID", 400)
                    # Disabled preconfiguration is allowed. Enabled configuration
                    # requires usable CHAT defaults; later disable is fail-closed.
                    if body.is_enabled and (not provider.is_enabled or not model.is_enabled or model.model_kind != "CHAT"):
                        raise BoundaryError("AI_ADMIN_DEFAULTS_INVALID", 400)
                    if row is None:
                        row = AiTenantConfiguration(tenant_id=tenant_id)
                        session.add(row)
                    row.default_provider_id, row.default_model_id = provider.id, model.id
                    for key, value in body.model_dump(exclude={"default_provider_code", "default_model_code"}).items():
                        setattr(row, key, value)
                    await session.flush()
                if row is None:
                    raise BoundaryError("AI_ADMIN_TENANT_CONFIGURATION_NOT_FOUND", 404)
                provider = await session.get(AiProvider, row.default_provider_id) if row.default_provider_id else None
                model = await session.get(AiModel, row.default_model_id) if row.default_model_id else None
                return dict(tenant_id=row.tenant_id, default_provider_code=provider.code if provider else None,
                    default_model_code=model.code if model else None, is_enabled=row.is_enabled, max_output_tokens=row.max_output_tokens,
                    daily_total_token_budget=row.daily_total_token_budget, monthly_total_token_budget=row.monthly_total_token_budget,
                    created_at=row.created_at, updated_at=row.updated_at)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
