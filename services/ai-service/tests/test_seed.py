import asyncio
from uuid import uuid4

from sqlalchemy import func, select

from app.core.config import Settings
from app.db.seed import MODEL_CODE, PROVIDER_CODE, seed_development
from app.db.session import Database
from app.models import AiModel, AiProvider
from conftest import migrate, test_database_url as database_url


async def test_development_seed_workflow():
    url = database_url("seed")
    migrate(url, "downgrade", "base")
    migrate(url)
    database = Database(url)
    try:
        disabled = Settings(AI_ENVIRONMENT="Development", ConnectionStrings__DefaultConnection=url)
        production = Settings(AI_ENVIRONMENT="Production", DevelopmentSeed__Enabled=True, ConnectionStrings__DefaultConnection=url)
        development = Settings(AI_ENVIRONMENT="Development", DevelopmentSeed__Enabled=True, ConnectionStrings__DefaultConnection=url)
        assert await seed_development(disabled, database) is False
        assert await seed_development(production, database) is False
        assert await seed_development(development, database) is True
        async with database.sessions() as session:
            provider = await session.scalar(select(AiProvider).where(AiProvider.code == PROVIDER_CODE))
            model = await session.scalar(select(AiModel).where(AiModel.code == MODEL_CODE))
            original_ids = (provider.id, model.id)
            assert not provider.is_enabled and not model.is_enabled
            assert provider.adapter_type == "OPENAI_COMPATIBLE"
            assert provider.secret_reference == "secret://development/not-configured" and provider.base_url is None
        assert await seed_development(development, database) is True
        async with database.sessions.begin() as session:
            provider = await session.get(AiProvider, original_ids[0])
            model = await session.get(AiModel, original_ids[1])
            provider.display_name = "Preserve administrator metadata"
            model.display_name = "Preserve model metadata"
            session.add(AiProvider(id=uuid4(), code="unrelated", display_name="Unrelated", provider_kind="LOCAL"))
        await asyncio.gather(seed_development(development, database), seed_development(development, database))
        async with database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiProvider)) == 2
            assert await session.scalar(select(func.count()).select_from(AiModel)) == 1
            assert (await session.get(AiProvider, original_ids[0])).display_name == "Preserve administrator metadata"
            assert (await session.get(AiModel, original_ids[1])).display_name == "Preserve model metadata"
    finally:
        await database.close()
