"""Migration preservation checks against disposable PostgreSQL only."""
import importlib
import json

import pytest
from alembic.migration import MigrationContext
from alembic.operations import Operations
from sqlalchemy import select, text
from sqlalchemy.exc import DBAPIError
from sqlalchemy.ext.asyncio import create_async_engine

from app.models import AiModel
from app.models.runtime import AiRuntimeModels

pytestmark = pytest.mark.integration


@pytest.mark.parametrize('invalid_reference', [False, True])
async def test_policy_removal_preserves_models_or_rolls_back_on_invalid_selection(ai_host, monkeypatch, invalid_reference):
    async with ai_host.database.sessions.begin() as session:
        models = {row.model_kind: row.id for row in (await session.scalars(select(AiModel))).all()}
        session.add(AiRuntimeModels(id=1, chat_model_id=models['CHAT'], embedding_model_id=models['EMBEDDING']))
    migration = importlib.import_module('app.migrations.versions.f9a2c7d4b810_remove_usage_policy')
    # Use the same database owner as startup migrations so recreated tables retain the runtime privileges.
    engine = create_async_engine(ai_host.settings.connection_string.get_secret_value())

    def apply(connection, direction):
        monkeypatch.setattr(migration, 'op', Operations(MigrationContext.configure(connection)))
        getattr(migration, direction)()

    try:
        async with engine.begin() as connection:
            await connection.run_sync(lambda conn: apply(conn, 'downgrade'))
            config = (await connection.scalar(text('SELECT configuration FROM public.ai_usage_policy WHERE id=1')))
            config['question_max_chars'] = 1500
            if invalid_reference:
                config['runtime_models']['chat']['model_code'] = 'missing-model'
            await connection.execute(text('UPDATE public.ai_usage_policy SET configuration=CAST(:value AS jsonb) WHERE id=1'),
                {'value': json.dumps(config)})
        if invalid_reference:
            with pytest.raises(DBAPIError):
                async with engine.begin() as connection:
                    await connection.run_sync(lambda conn: apply(conn, 'upgrade'))
            async with engine.connect() as connection:
                assert await connection.scalar(text("SELECT to_regclass('public.ai_runtime_models')")) is None
                assert await connection.scalar(text('SELECT configuration FROM public.ai_usage_policy WHERE id=1')) == config
        else:
            async with engine.begin() as connection:
                await connection.run_sync(lambda conn: apply(conn, 'upgrade'))
                assert await connection.scalar(text("SELECT to_regclass('public.ai_usage_policy')")) is None
            async with ai_host.database.sessions() as session:
                row = await session.get(AiRuntimeModels, 1)
                assert (row.chat_model_id, row.embedding_model_id) == (models['CHAT'], models['EMBEDDING'])
                assert set((await session.scalars(select(AiModel.id))).all()) == set(models.values())
    finally:
        await engine.dispose()
