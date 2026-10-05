import asyncio
from uuid import UUID, uuid5

from sqlalchemy import select, text
from sqlalchemy.dialects.postgresql import insert

from app.core.config import Settings
from app.db.session import Database
from app.models import AiModel, AiProvider, AiTenantConfiguration
from app.services.model_selector import validate_base_url

PROVIDER_CODE = "development-disabled"
MODEL_CODE = "development-disabled-model"
OLLAMA_PROVIDER_ID = UUID("10000000-0000-4000-8000-000000000003")
OLLAMA_MODEL_ID = UUID("10000000-0000-4000-8000-000000000004")
OLLAMA_PROVIDER_CODE = "ollama-local"
OLLAMA_MODEL_CODE = "ollama-local-chat"


class DevelopmentOwnershipConflict(RuntimeError):
    def __init__(self):
        super().__init__("Development Ollama bootstrap ownership conflict; existing data was not overwritten")


async def seed_ollama(session, settings: Settings) -> None:
    # Only this explicit Development bootstrap owns these deterministic IDs.
    # Serialize concurrent bootstraps without imposing locks on normal delivery.
    await session.execute(text("SELECT pg_advisory_xact_lock(1000000003)"))
    base_url = validate_base_url(settings.dev_ollama_base_url, "LOCAL", "Development")
    await session.execute(insert(AiProvider).values(
        id=OLLAMA_PROVIDER_ID, code=OLLAMA_PROVIDER_CODE, display_name="Local development Ollama",
        provider_kind="LOCAL", adapter_type="OPENAI_COMPATIBLE", base_url=base_url,
        secret_reference=None, is_enabled=True,
    ).on_conflict_do_nothing())
    provider = await session.scalar(select(AiProvider).where(AiProvider.code == OLLAMA_PROVIDER_CODE).with_for_update())
    if (provider is None or provider.id != OLLAMA_PROVIDER_ID or provider.provider_kind != "LOCAL"
            or provider.adapter_type != "OPENAI_COMPATIBLE" or provider.secret_reference is not None):
        raise DevelopmentOwnershipConflict()
    await session.execute(insert(AiModel).values(
        id=OLLAMA_MODEL_ID, provider_id=OLLAMA_PROVIDER_ID, code=OLLAMA_MODEL_CODE,
        display_name="Local development Ollama chat", provider_model_name=settings.dev_ollama_model,
        model_kind="CHAT", is_enabled=True,
    ).on_conflict_do_nothing())
    model = await session.scalar(select(AiModel).where(AiModel.provider_id == OLLAMA_PROVIDER_ID, AiModel.code == OLLAMA_MODEL_CODE).with_for_update())
    if model is None or model.id != OLLAMA_MODEL_ID or model.model_kind != "CHAT":
        raise DevelopmentOwnershipConflict()
    tenant_row_id = uuid5(OLLAMA_PROVIDER_ID, str(settings.dev_ollama_tenant_id))
    await session.execute(insert(AiTenantConfiguration).values(
        id=tenant_row_id, tenant_id=settings.dev_ollama_tenant_id,
        default_provider_id=OLLAMA_PROVIDER_ID, default_model_id=OLLAMA_MODEL_ID, is_enabled=True,
    ).on_conflict_do_nothing())
    tenant = await session.scalar(select(AiTenantConfiguration).where(
        AiTenantConfiguration.tenant_id == settings.dev_ollama_tenant_id).with_for_update())
    if (tenant is None or tenant.id != tenant_row_id or tenant.default_provider_id != OLLAMA_PROVIDER_ID
            or tenant.default_model_id != OLLAMA_MODEL_ID):
        raise DevelopmentOwnershipConflict()
    # Mutable operational values only on proven bootstrap-owned rows. Preserve
    # display names/budgets and all unrelated administrator records.
    provider.base_url, provider.is_enabled = base_url, True
    model.provider_model_name, model.is_enabled = settings.dev_ollama_model, True
    tenant.is_enabled = True


async def seed_development(settings: Settings, database: Database) -> bool:
    if settings.environment != "Development" or not settings.development_seed_enabled:
        return False
    if database.sessions is None:
        raise RuntimeError("Database is not configured")
    async with database.sessions.begin() as session:
        # Natural-key conflicts are create-missing-only, including concurrent runs.
        await session.execute(insert(AiProvider).values(
            id=UUID("10000000-0000-4000-8000-000000000001"), code=PROVIDER_CODE,
            display_name="Development disabled provider", provider_kind="LOCAL", adapter_type="OPENAI_COMPATIBLE",
            secret_reference="secret://development/not-configured", is_enabled=False,
        ).on_conflict_do_nothing(index_elements=[AiProvider.code]))
        provider_id = await session.scalar(select(AiProvider.id).where(AiProvider.code == PROVIDER_CODE))
        await session.execute(insert(AiModel).values(
            id=UUID("10000000-0000-4000-8000-000000000002"), provider_id=provider_id,
            code=MODEL_CODE, display_name="Development disabled model",
            provider_model_name="development-disabled-model", model_kind="CHAT", is_enabled=False,
        ).on_conflict_do_nothing())
        if settings.dev_ollama_enabled:
            await seed_ollama(session, settings)
    return True


async def main() -> None:
    settings = Settings()
    database = Database(settings.connection_string.get_secret_value() if settings.connection_string else None)
    try:
        enabled = await seed_development(settings, database)
        print("Development seed completed" if enabled else "Development seed disabled")
    except DevelopmentOwnershipConflict:
        raise SystemExit("Development Ollama bootstrap ownership conflict; no data overwritten") from None
    except Exception:
        raise SystemExit("Development seed failed; check database configuration and migration") from None
    finally:
        await database.close()


if __name__ == "__main__":
    asyncio.run(main())
