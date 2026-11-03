from sqlalchemy import exists, select
from sqlalchemy.exc import IntegrityError, SQLAlchemyError

from app.api.dependencies.service_auth import BoundaryError
from app.db.tenancy import across_associations
from app.models.entitlement import AiEntitlementProjection
from app.models import AiExecution, AiModel, AiProvider
from app.core.errors import ErrorCode, ExecutionError
from app.providers.model_selector import validate_base_url


def metadata(row):
    # Explicit allowlists.
    if isinstance(row, AiProvider):
        fields = ("id", "code", "display_name", "base_url", "is_enabled", "created_at", "updated_at")
        return {key: getattr(row, key) for key in fields}
    fields = ("id", "provider_id", "code", "display_name", "provider_model_name", "model_kind", "context_window", "max_output_tokens", "is_enabled", "created_at", "updated_at")
    return {key: getattr(row, key) for key in fields}


async def used_anywhere(session, condition) -> bool:
    """Execution history in any association (and in public, kept from before a cutover)."""
    return any(await across_associations(session, lambda: session.scalar(select(exists().where(condition))), include_public=True))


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
                    historical = AiExecution.provider_id == provider.id
                else:
                    row = await session.scalar(select(AiModel).where(AiModel.provider_id == provider.id, AiModel.code == model_code).with_for_update())
                    if row is None:
                        raise BoundaryError("AI_ADMIN_MODEL_NOT_FOUND", 404)
                    policy["model_code"] = model_code
                    historical = AiExecution.model_id == row.id
                if await used_anywhere(session, historical):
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

    async def test_connection(self, provider_code, model_code=None, *, discovery=False):
        from app.features.admin_configuration.provider_connection import ProviderConnectionTester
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
            return await ProviderConnectionTester(self.settings).test(provider_data, model_data, discovery=discovery)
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
            base_url = validate_base_url(body.base_url)
        except ExecutionError:
            raise BoundaryError("AI_ADMIN_PROVIDER_CONFIGURATION_INVALID", 400) from None
        try:
            async with self.database.sessions.begin() as session:
                row = await session.scalar(select(AiProvider).where(AiProvider.code == code).with_for_update())
                if row is None:
                    row = AiProvider(code=code)
                    session.add(row)
                for key, value in body.model_dump().items():
                    setattr(row, key, base_url if key == "base_url" else value)
                await session.flush()
                return metadata(row)
        except IntegrityError:
            raise BoundaryError("AI_ADMIN_CONFIGURATION_CONFLICT", 409) from None
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None

    async def put_model(self, code, body):
        from app.features.admin_configuration.provider_connection import ProviderConnectionTester
        try:
            async with self.database.sessions() as session:
                provider = await session.scalar(select(AiProvider).where(AiProvider.code == body.provider_code))
                if provider is None:
                    raise BoundaryError("AI_ADMIN_PROVIDER_NOT_FOUND", 404)
                target = metadata(provider)
            # Metadata only, outside the transaction. Offline/unknown providers
            # remain configurable; a known incompatible model is rejected.
            kinds = await ProviderConnectionTester(self.settings).model_kinds(target, body.provider_model_name)
            if kinds is not None and body.model_kind not in kinds:
                raise BoundaryError("AI_ADMIN_MODEL_KIND_UNSUPPORTED", 400)
            async with self.database.sessions.begin() as session:
                provider = await session.scalar(select(AiProvider).where(AiProvider.code == body.provider_code).with_for_update())
                if provider is None:
                    raise BoundaryError("AI_ADMIN_PROVIDER_NOT_FOUND", 404)
                if provider.id != target["id"] or provider.updated_at != target["updated_at"]:
                    raise BoundaryError("AI_ADMIN_CONFIGURATION_CONFLICT", 409)
                row = await session.scalar(select(AiModel).where(AiModel.provider_id == provider.id, AiModel.code == code).with_for_update())
                duplicate = await session.scalar(select(exists().where(
                    AiModel.provider_id == provider.id, AiModel.provider_model_name == body.provider_model_name,
                    AiModel.model_kind == body.model_kind, AiModel.code != code)))
                if duplicate:
                    raise BoundaryError("AI_ADMIN_MODEL_KIND_ALREADY_CONFIGURED", 409)
                if row is None:
                    row = AiModel(code=code, provider_id=provider.id)
                    session.add(row)
                elif row.provider_model_name != body.provider_model_name or row.model_kind != body.model_kind:
                    if await used_anywhere(session, AiExecution.model_id == row.id):
                        raise BoundaryError("AI_ADMIN_HISTORICAL_IDENTITY_CONFLICT", 409)
                for key, value in body.model_dump(exclude={"provider_code"}).items():
                    setattr(row, key, value)
                await session.flush()
                return metadata(row)
        except IntegrityError:
            raise BoundaryError("AI_ADMIN_CONFIGURATION_CONFLICT", 409) from None
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
