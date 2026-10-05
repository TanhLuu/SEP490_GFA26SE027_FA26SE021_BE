import asyncio
from uuid import uuid4

from sqlalchemy import delete, func, select
import pytest
from pydantic import ValidationError

from app.core.config import Settings
from app.db.seed import (MODEL_CODE, PROVIDER_CODE, seed_development,
    OLLAMA_PROVIDER_ID, OLLAMA_MODEL_ID, OLLAMA_PROVIDER_CODE, OLLAMA_MODEL_CODE, DevelopmentOwnershipConflict)
from app.db.session import Database
from app.models import AiModel, AiProvider, AiTenantConfiguration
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
        assert not development.dev_ollama_enabled
        tenant = uuid4()
        options = dict(AI_ENVIRONMENT="Development", DevelopmentSeed__Enabled=True,
                       AI_DEV_OLLAMA_ENABLED=True, AI_DEV_OLLAMA_BASE_URL="http://controlled-ollama:11434",
                       AI_DEV_OLLAMA_MODEL="controlled-chat:latest", AI_DEV_OLLAMA_TENANT_ID=tenant,
                       ConnectionStrings__DefaultConnection=url)
        for missing in ("AI_DEV_OLLAMA_MODEL", "AI_DEV_OLLAMA_TENANT_ID", "AI_DEV_OLLAMA_BASE_URL"):
            with pytest.raises(ValidationError):
                Settings(**{key: value for key, value in options.items() if key != missing})
        for invalid in (" ", "model\x00", "x" * 129):
            with pytest.raises(ValidationError):
                Settings(**{**options, "AI_DEV_OLLAMA_MODEL": invalid})
        assert await seed_development(Settings(**{**options, "AI_ENVIRONMENT": "Production"}), database) is False
        assert await seed_development(Settings(**{**options, "DevelopmentSeed__Enabled": False}), database) is False
        ollama = Settings(**options)
        await asyncio.gather(seed_development(ollama, database), seed_development(ollama, database))
        async with database.sessions() as session:
            provider = await session.get(AiProvider, OLLAMA_PROVIDER_ID)
            model = await session.get(AiModel, OLLAMA_MODEL_ID)
            configuration = await session.scalar(select(AiTenantConfiguration).where(AiTenantConfiguration.tenant_id == tenant))
            assert provider.code == OLLAMA_PROVIDER_CODE and provider.is_enabled
            assert provider.provider_kind == "LOCAL" and provider.adapter_type == "OPENAI_COMPATIBLE"
            assert provider.secret_reference is None and provider.base_url == options["AI_DEV_OLLAMA_BASE_URL"]
            assert model.code == OLLAMA_MODEL_CODE and model.model_kind == "CHAT" and model.is_enabled
            assert configuration.is_enabled and configuration.default_provider_id == provider.id and configuration.default_model_id == model.id
            assert await session.scalar(select(func.count()).select_from(AiProvider)) == 3
            assert await session.scalar(select(func.count()).select_from(AiModel)) == 2
        await seed_development(Settings(**{**options, "AI_DEV_OLLAMA_MODEL": "another-installed-model", "AI_DEV_OLLAMA_BASE_URL": "http://controlled-ollama:11435"}), database)
        async with database.sessions.begin() as session:
            assert (await session.get(AiModel, OLLAMA_MODEL_ID)).provider_model_name == "another-installed-model"
            assert (await session.get(AiProvider, OLLAMA_PROVIDER_ID)).base_url.endswith(":11435")
            configuration = await session.scalar(select(AiTenantConfiguration).where(AiTenantConfiguration.tenant_id == tenant))
            await session.delete(configuration)
            await session.flush()
            session.add(AiTenantConfiguration(tenant_id=tenant))  # Unknown tenant configuration ownership.
        with pytest.raises(DevelopmentOwnershipConflict):
            await seed_development(ollama, database)
        async with database.sessions.begin() as session:
            assert (await session.get(AiModel, OLLAMA_MODEL_ID)).provider_model_name == "another-installed-model"
            await session.execute(delete(AiTenantConfiguration).where(AiTenantConfiguration.tenant_id == tenant))
            await session.execute(delete(AiModel).where(AiModel.id == OLLAMA_MODEL_ID))
            session.add(AiModel(provider_id=OLLAMA_PROVIDER_ID, code=OLLAMA_MODEL_CODE, display_name="Unknown model", provider_model_name="preserve-me", model_kind="CHAT"))
        with pytest.raises(DevelopmentOwnershipConflict):
            await seed_development(ollama, database)
        async with database.sessions.begin() as session:
            unknown_model = await session.scalar(select(AiModel).where(AiModel.provider_id == OLLAMA_PROVIDER_ID, AiModel.code == OLLAMA_MODEL_CODE))
            assert unknown_model.provider_model_name == "preserve-me"
            await session.delete(unknown_model)
            await session.execute(delete(AiProvider).where(AiProvider.id == OLLAMA_PROVIDER_ID))
            session.add(AiProvider(code=OLLAMA_PROVIDER_CODE, display_name="Unknown provider", provider_kind="LOCAL", base_url="http://preserve-me"))
        with pytest.raises(DevelopmentOwnershipConflict):
            await seed_development(ollama, database)
        async with database.sessions() as session:
            unknown = await session.scalar(select(AiProvider).where(AiProvider.code == OLLAMA_PROVIDER_CODE))
            assert unknown.id != OLLAMA_PROVIDER_ID and unknown.base_url == "http://preserve-me"
            assert (await session.get(AiProvider, original_ids[0])).display_name == "Preserve administrator metadata"
    finally:
        await database.close()
