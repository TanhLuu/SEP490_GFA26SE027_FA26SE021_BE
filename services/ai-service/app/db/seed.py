import asyncio
from uuid import UUID

from sqlalchemy import select
from sqlalchemy.dialects.postgresql import insert

from app.core.config import Settings
from app.db.session import Database
from app.models import AiModel, AiProvider

PROVIDER_CODE = "development-disabled"
MODEL_CODE = "development-disabled-model"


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
    return True


async def main() -> None:
    settings = Settings()
    database = Database(settings.connection_string.get_secret_value() if settings.connection_string else None)
    try:
        enabled = await seed_development(settings, database)
        print("Development seed completed" if enabled else "Development seed disabled")
    except Exception:
        raise SystemExit("Development seed failed; check database configuration and migration") from None
    finally:
        await database.close()


if __name__ == "__main__":
    asyncio.run(main())
