from sqlalchemy import exists, select
from sqlalchemy.exc import IntegrityError, SQLAlchemyError

from app.api.dependencies.service_auth import BoundaryError
from app.models.entitlement import AiEntitlementProjection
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

    async def delete_provider(self, code):
        return await self._delete(code)

    async def delete_model(self, provider_code, code):
        return await self._delete(provider_code, code)

    async def _delete(self, provider_code, model_code=None):
        try:
            async with self.database.sessions.begin() as session:
                provider = await session.scalar(select(AiProvider).where(AiProvider.code == provider_code).with_for_update())
                if provider is None:
                    raise BoundaryError("AI_ADMIN_PROVIDER_NOT_FOUND", 404)
                row = provider
                policy = {"provider_code": provider_code}
                if model_code is None:
                    referenced = await session.scalar(select(exists().where(AiModel.provider_id == provider.id)))
                    if referenced:
                        raise BoundaryError("AI_ADMIN_PROVIDER_HAS_MODELS", 409)
                    historical = exists().where(AiExecution.provider_id == provider.id)
                    legacy = exists().where(AiTenantConfiguration.default_provider_id == provider.id)
                else:
                    row = await session.scalar(select(AiModel).where(AiModel.provider_id == provider.id, AiModel.code == model_code).with_for_update())
                    if row is None:
                        raise BoundaryError("AI_ADMIN_MODEL_NOT_FOUND", 404)
                    policy["model_code"] = model_code
                    historical = exists().where(AiExecution.model_id == row.id)
                    legacy = exists().where(AiTenantConfiguration.default_model_id == row.id)
                if await session.scalar(select(historical | legacy)):
                    raise BoundaryError("AI_ADMIN_RESOURCE_IN_USE", 409)
                if await session.scalar(select(exists().where(AiEntitlementProjection.ai_models.contains([policy])))):
                    raise BoundaryError("AI_ADMIN_PACKAGE_REFERENCE", 409)
                await session.delete(row)
                await session.flush()
                return {"deleted": True}
        except IntegrityError:
            # RESTRICT FKs remain the final protection against concurrent use.
            raise BoundaryError("AI_ADMIN_RESOURCE_IN_USE", 409) from None
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None

    async def test_connection(self, provider_code, model_code=None):
        from app.services.provider_connection import ProviderConnectionTester
        try:
            async with self.database.sessions() as session:
                provider = await session.scalar(select(AiProvider).where(AiProvider.code == provider_code))
                if provider is None:
                    raise BoundaryError("AI_ADMIN_PROVIDER_NOT_FOUND", 404)
                model = None
                if model_code is not None:
                    model = await session.scalar(select(AiModel).where(AiModel.provider_id == provider.id, AiModel.code == model_code))
                    if model is None:
                        raise BoundaryError("AI_ADMIN_MODEL_NOT_FOUND", 404)
                provider_data, model_data = metadata(provider), metadata(model) if model else None
            # The database session is closed before outbound HTTP.
            return await ProviderConnectionTester(self.settings).test(provider_data, model_data)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None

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

    async def model_policy(self, tenant_id):
        try:
            async with self.database.sessions() as session:
                row = await session.get(AiEntitlementProjection, (tenant_id, "AI_ACCESS"))
                return dict(tenant_id=tenant_id, ai_models=row.ai_models if row else None,
                    ai_token_policy=row.ai_token_policy if row else None,
                    source_plan_version_id=row.source_plan_version_id if row else None,
                    effective_until=row.effective_until if row else None)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
