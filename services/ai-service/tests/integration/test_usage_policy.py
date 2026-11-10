"""Migration preserves the latest configuration; subsequent saves replace that row."""
import asyncio
from pathlib import Path
from uuid import uuid4

import pytest
from alembic import command
from alembic.config import Config
from sqlalchemy import func, select, text
from sqlalchemy.exc import IntegrityError

from app.core.config import Settings
from app.db.session import Database
from app.features.entitlement.usage_policy import UsagePolicyService
from app.features.entitlement.usage_policy_schemas import DEFAULT_USAGE_CONFIGURATION, UsagePolicyChange
from app.models import AiModel, AiProvider, AiUsagePolicy


def test_migration_keeps_latest_and_saves_replace_singleton(database_url):
    config = Config(str(Path(__file__).resolve().parents[2] / 'alembic.ini'))
    command.downgrade(config, 'e1b3d5f7a926')

    async def seed_revisions():
        db = Database(database_url)
        try:
            async with db.sessions.begin() as session:
                # Insert out of order to prove that migration selects by version, not physical order.
                await session.execute(text("INSERT INTO ai_usage_policy_revisions VALUES "
                    "(:id1, 7, :actor, CAST(:latest AS jsonb), now()), "
                    "(:id2, 2, :actor, CAST(:older AS jsonb), now())"),
                    dict(id1=uuid4(), id2=uuid4(), actor=uuid4(),
                        latest=DEFAULT_USAGE_CONFIGURATION.model_copy(update={'answer_style': 'CONCISE'}).model_dump_json(),
                        older=DEFAULT_USAGE_CONFIGURATION.model_dump_json()))
        finally:
            await db.close()
    asyncio.run(seed_revisions())
    command.upgrade(config, 'head')

    async def verify():
        db = Database(database_url)
        try:
            service = UsagePolicyService(db, Settings())
            assert (await service.get())['configuration']['answer_style'] == 'CONCISE'
            async with db.sessions.begin() as session:
                assert await session.scalar(text("SELECT to_regclass('public.ai_usage_policy_revisions')")) is None
                columns = (await session.execute(text("SELECT column_name FROM information_schema.columns "
                    "WHERE table_schema='public' AND table_name='ai_usage_policy'"))).scalars().all()
                assert set(columns) == {'id', 'configuration'}
                provider = AiProvider(code='policy-fixture', display_name='Fixture', is_enabled=True)
                session.add(provider)
                await session.flush()
                session.add(AiModel(provider_id=provider.id, code='policy-fixture', display_name='Fixture',
                    provider_model_name='fixture', model_kind='CHAT', context_window=131072,
                    max_output_tokens=32768, is_enabled=True))
            await asyncio.gather(*(service.change(UsagePolicyChange(configuration=DEFAULT_USAGE_CONFIGURATION)) for _ in range(3)))
            async with db.sessions() as session:
                assert await session.scalar(select(func.count()).select_from(AiUsagePolicy)) == 1
                assert (await session.get(AiUsagePolicy, 1)).configuration == DEFAULT_USAGE_CONFIGURATION.model_dump()
            with pytest.raises(IntegrityError):
                async with db.sessions.begin() as session:
                    session.add(AiUsagePolicy(id=2, configuration=DEFAULT_USAGE_CONFIGURATION.model_dump()))
        finally:
            await db.close()
    asyncio.run(verify())
