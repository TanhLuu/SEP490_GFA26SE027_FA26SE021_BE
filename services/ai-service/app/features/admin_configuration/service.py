from sqlalchemy import exists, func, select, update, text
from sqlalchemy.exc import IntegrityError, SQLAlchemyError

from app.core.errors import BoundaryError
from app.db.tenancy import across_associations
from app.models import AiExecution, AiModel, AiProvider
from app.core.errors import ErrorCode, ExecutionError
from app.providers.model_selector import validate_base_url
from app.features.admin_configuration.runtime import CONFIGURATION_LOCK, pin_runtime_defaults, selected_in_runtime


def metadata(row):
    # Explicit allowlists.
    if isinstance(row, AiProvider):
        fields = ("id", "code", "display_name", "base_url", "is_enabled", "max_concurrency", "created_at", "updated_at")
        return {key: getattr(row, key) for key in fields}
    fields = ("id", "provider_id", "code", "display_name", "provider_model_name", "model_kind", "context_window", "max_output_tokens", "is_enabled", "created_at", "updated_at")
    return {key: getattr(row, key) for key in fields}


async def used_anywhere(session, condition) -> bool:
    """Execution history in any association."""
    return any(await across_associations(session, lambda: session.scalar(select(exists().where(condition)))))


async def vector_used(session, model_id):
    from app.models import AiContextEmbedding, AiMatchUnitEmbedding
    for table in (AiContextEmbedding, AiMatchUnitEmbedding):
        if any(await across_associations(session, lambda: session.scalar(select(exists().where(table.model_id == model_id))))):
            return True
    return False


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
                await session.execute(text("SELECT pg_advisory_xact_lock(:key)"), {"key": CONFIGURATION_LOCK})
                await pin_runtime_defaults(session, self.settings)
                provider = await session.scalar(select(AiProvider).where(AiProvider.code == provider_code).with_for_update())
                if provider is None:
                    raise BoundaryError("AI_ADMIN_PROVIDER_NOT_FOUND", 404)
                row = provider
                if model_code is None:
                    referenced = await session.scalar(select(exists().where(AiModel.provider_id == provider.id)))
                    if referenced:
                        raise BoundaryError("AI_ADMIN_PROVIDER_HAS_MODELS", 409)
                    historical = AiExecution.provider_id == provider.id
                else:
                    row = await session.scalar(select(AiModel).where(AiModel.provider_id == provider.id, AiModel.code == model_code).with_for_update())
                    if row is None:
                        raise BoundaryError("AI_ADMIN_MODEL_NOT_FOUND", 404)
                    historical = AiExecution.model_id == row.id
                if await selected_in_runtime(session, self.settings, provider_code, model_code):
                    raise BoundaryError("AI_RUNTIME_RESOURCE_IN_USE", 409)
                if await used_anywhere(session, historical):
                    raise BoundaryError("AI_ADMIN_RESOURCE_IN_USE", 409)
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
                await session.execute(text("SELECT pg_advisory_xact_lock(:key)"), {"key": CONFIGURATION_LOCK})
                await pin_runtime_defaults(session, self.settings)
                row = await session.scalar(select(AiProvider).where(AiProvider.code == code).with_for_update())
                if row is None:
                    row = AiProvider(code=code)
                    session.add(row)
                else:
                    address_changed = (row.base_url or '').rstrip('/') != base_url
                    if (address_changed or not body.is_enabled) and await selected_in_runtime(session, self.settings, code):
                        raise BoundaryError('AI_RUNTIME_RESOURCE_IN_USE', 409)
                    if address_changed:
                        models = (await session.scalars(select(AiModel).where(AiModel.provider_id == row.id))).all()
                        if await used_anywhere(session, AiExecution.provider_id == row.id) or any([
                                await vector_used(session, model.id) for model in models]):
                            raise BoundaryError('AI_ADMIN_HISTORICAL_IDENTITY_CONFLICT', 409)
                for key, value in body.model_dump().items():
                    setattr(row, key, base_url if key == "base_url" else value)
                await session.flush()
                # Slots belong to the model server: every provider registered for the same endpoint shares the count.
                await session.execute(update(AiProvider).where(
                    func.lower(func.rtrim(AiProvider.base_url, "/")) == base_url.lower(), AiProvider.id != row.id,
                    AiProvider.max_concurrency != body.max_concurrency).values(max_concurrency=body.max_concurrency))
                return metadata(row)
        except IntegrityError:
            raise BoundaryError("AI_ADMIN_CONFIGURATION_CONFLICT", 409) from None
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None

    async def put_model(self, code, body):
        from app.features.admin_configuration.provider_connection import ProviderConnectionTester
        limit = self.settings.model_context_window_max
        if body.context_window is None:
            body = body.model_copy(update={"context_window": limit})
        if body.context_window > limit:
            raise BoundaryError("AI_ADMIN_CONTEXT_WINDOW_EXCEEDS_SERVER", 400)
        if body.max_output_tokens is not None and body.max_output_tokens > body.context_window:
            raise BoundaryError("AI_ADMIN_CONFIGURATION_INVALID", 400)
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
                await session.execute(text("SELECT pg_advisory_xact_lock(:key)"), {"key": CONFIGURATION_LOCK})
                await pin_runtime_defaults(session, self.settings)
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
                else:
                    identity_changed = row.provider_model_name != body.provider_model_name or row.model_kind != body.model_kind
                    if (identity_changed or not body.is_enabled) and await selected_in_runtime(
                            session, self.settings, body.provider_code, code):
                        raise BoundaryError('AI_RUNTIME_RESOURCE_IN_USE', 409)
                    if identity_changed and (await used_anywhere(session, AiExecution.model_id == row.id)
                                             or await vector_used(session, row.id)):
                        raise BoundaryError('AI_ADMIN_HISTORICAL_IDENTITY_CONFLICT', 409)
                for key, value in body.model_dump(exclude={"provider_code"}).items():
                    setattr(row, key, value)
                await session.flush()
                return metadata(row)
        except IntegrityError:
            raise BoundaryError("AI_ADMIN_CONFIGURATION_CONFLICT", 409) from None
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
