from sqlalchemy import exists, select
from sqlalchemy.exc import IntegrityError, SQLAlchemyError

from app.api.dependencies.service_auth import BoundaryError
from app.db.base import utc_now
from app.db.tenancy import across_associations
from app.models.entitlement import AiEntitlementProjection
from app.models import AiExecution, AiModel, AiProvider
from app.providers.registry import descriptor, list_descriptors
from app.services.errors import ErrorCode, ExecutionError
from app.services.model_selector import validate_base_url
from app.services.provider_credentials import CredentialEncryptionUnavailable, ProviderCredentials
from app.services.token_budget import lock_tenant
from app.services.token_estimation import estimate


def metadata(row):
    # Explicit allowlists; the sealed key is reported only as configured or not.
    if isinstance(row, AiProvider):
        fields = ("id", "code", "display_name", "provider_kind", "adapter_type", "base_url", "credential_updated_at", "is_enabled", "created_at", "updated_at")
        return {**{key: getattr(row, key) for key in fields}, "credential_configured": row.credential_ciphertext is not None}
    fields = ("id", "provider_id", "code", "display_name", "provider_model_name", "model_kind", "context_window", "max_output_tokens", "is_enabled", "created_at", "updated_at")
    return {key: getattr(row, key) for key in fields}


async def used_anywhere(session, condition) -> bool:
    """Execution history in any association (and in public, kept from before a cutover)."""
    return any(await across_associations(session, lambda: session.scalar(select(exists().where(condition))), include_public=True))


def connection_target(row: AiProvider) -> dict:
    """Internal-only provider view for connection probes; carries the sealed key."""
    return {**metadata(row), "credential_ciphertext": row.credential_ciphertext,
            "credential_key_version": row.credential_key_version}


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
                provider_data, model_data = connection_target(provider), metadata(model) if model else None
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

    def list_adapters(self):
        return list_descriptors()

    async def put_provider(self, code, body):
        try:
            base_url = validate_base_url(body.base_url, body.provider_kind, self.settings.environment)
        except ExecutionError:
            raise BoundaryError("AI_ADMIN_PROVIDER_CONFIGURATION_INVALID", 400) from None
        credentials = ProviderCredentials(self.settings)
        try:
            async with self.database.sessions.begin() as session:
                row = await session.scalar(select(AiProvider).where(AiProvider.code == code).with_for_update())
                adapter_changed = False
                if row is None:
                    row = AiProvider(code=code)
                    session.add(row)
                elif row.provider_kind != body.provider_kind or row.adapter_type != body.adapter_type:
                    if await used_anywhere(session, AiExecution.provider_id == row.id):
                        raise BoundaryError("AI_ADMIN_HISTORICAL_IDENTITY_CONFLICT", 409)
                    adapter_changed = row.adapter_type != body.adapter_type
                for key, value in body.model_dump(exclude={"api_key", "clear_api_key"}).items():
                    setattr(row, key, base_url if key == "base_url" else value)
                # A key issued for one protocol is meaningless for another.
                if body.clear_api_key or (adapter_changed and body.api_key is None):
                    row.credential_ciphertext = row.credential_key_version = None
                    row.credential_updated_at = utc_now()
                await session.flush()  # The sealed key is bound to the row id.
                if body.api_key is not None:
                    try:
                        sealed, version = credentials.protect(row.id, body.api_key.get_secret_value())
                    except CredentialEncryptionUnavailable:
                        raise BoundaryError("AI_CREDENTIAL_ENCRYPTION_UNAVAILABLE", 503) from None
                    row.credential_ciphertext, row.credential_key_version = sealed, version
                    row.credential_updated_at = utc_now()
                if row.is_enabled and descriptor(row.adapter_type).requires_api_key and row.credential_ciphertext is None:
                    raise BoundaryError("AI_ADMIN_API_KEY_REQUIRED", 400)
                await session.flush()
                return metadata(row)
        except IntegrityError:
            raise BoundaryError("AI_ADMIN_CONFIGURATION_CONFLICT", 409) from None
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None

    async def put_model(self, code, body):
        from app.services.provider_connection import ProviderConnectionTester
        try:
            async with self.database.sessions() as session:
                provider = await session.scalar(select(AiProvider).where(AiProvider.code == body.provider_code))
                if provider is None:
                    raise BoundaryError("AI_ADMIN_PROVIDER_NOT_FOUND", 404)
                if body.model_kind == "EMBEDDING" and not descriptor(provider.adapter_type).supports_embeddings:
                    raise BoundaryError("AI_ADMIN_MODEL_KIND_UNSUPPORTED", 400)
                target = connection_target(provider)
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

    async def model_policy(self, tenant_id):
        from app.services.usage_policy import effective_settings
        runtime = await effective_settings(self.database, self.settings)
        try:
            async with self.database.sessions() as session:
                row = await session.get(AiEntitlementProjection, (tenant_id, "AI_ACCESS"))
                package_cap = (row.ai_token_policy or {}).get('max_output_tokens') if row else None
                effective = []
                for entry in (row.ai_models or ()) if row else ():
                    pair = (await session.execute(select(AiModel, AiProvider).join(AiProvider).where(
                        AiProvider.code == entry['provider_code'], AiModel.code == entry['model_code'], AiModel.model_kind == 'CHAT'))).first()
                    if pair:
                        model, provider = pair
                        def cap(value):
                            return min(x for x in (value,package_cap,model.max_output_tokens) if x is not None)
                        effective.append(dict(provider_code=provider.code,model_code=model.code,model_max_output_tokens=model.max_output_tokens,
                            chat=cap(runtime.assistant_max_output_tokens),summary=cap(runtime.assistant_summary_max_output_tokens),
                            matching=cap(runtime.matching_max_output_tokens),engagement=cap(runtime.engagement_max_output_tokens),
                            input_estimation=estimate((),runtime,model.provider_model_name)[1]))
                return dict(tenant_id=tenant_id, ai_models=row.ai_models if row else None,
                    ai_token_policy=row.ai_token_policy if row else None,
                    source_plan_version_id=row.source_plan_version_id if row else None,
                    effective_until=row.effective_until if row else None,
                    effective_limits=dict(policy_version=runtime.usage_policy_version,package_max_output_tokens=package_cap,models=effective))
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
