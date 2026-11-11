"""Category columns are nullable for existing projections and survive normal writes."""
import asyncio
from pathlib import Path
from uuid import uuid4

from alembic import command
from alembic.config import Config
from sqlalchemy import text
from app.db.session import Database


def test_category_migration_roundtrip_preserves_legacy_unit(database_url):
    config = Config(str(Path(__file__).resolve().parents[2] / 'alembic.ini'))
    command.downgrade(config, 'f6c8a1d3e205')
    candidate, unit, tenant = uuid4(), uuid4(), uuid4()

    async def seed():
        db = Database(database_url)
        try:
            async with db.sessions.begin() as session:
                await session.execute(text("INSERT INTO ai_match_candidates (id, tenant_id, candidate_type, external_candidate_id, source_version, profile_text, profile_sha256) VALUES (:id, :tenant, 'COMPANY', 'b2b:legacy-category', 'v1', 'Legacy profile', :hash)"), {'id': candidate, 'tenant': tenant, 'hash': 'a'*64})
                await session.execute(text("INSERT INTO ai_match_units (id, candidate_id, unit_index, kind, direction, content, content_sha256) VALUES (:id, :candidate, 0, 'POST', 'SELL', 'Legacy coffee', :hash)"), {'id': unit, 'candidate': candidate, 'hash': 'b'*64})
        finally:
            await db.close()
    asyncio.run(seed())
    command.upgrade(config, 'head')

    async def verify_and_write():
        db = Database(database_url)
        try:
            async with db.sessions.begin() as session:
                row = (await session.execute(text('SELECT category_code, parent_category_code FROM ai_match_units WHERE id=:id'), {'id': unit})).one()
                assert tuple(row) == (None, None)
                await session.execute(text("UPDATE ai_match_units SET category_code='FOOD_COFFEE', parent_category_code='FOOD' WHERE id=:id"), {'id': unit})
            async with db.sessions() as session:
                assert (await session.execute(text('SELECT category_code, parent_category_code FROM ai_match_units WHERE id=:id'), {'id': unit})).one() == ('FOOD_COFFEE', 'FOOD')
        finally:
            await db.close()
    asyncio.run(verify_and_write())
    command.downgrade(config, 'f6c8a1d3e205')
    command.upgrade(config, 'head')

    async def verify_rollback():
        db = Database(database_url)
        try:
            async with db.sessions() as session:
                row = (await session.execute(text('SELECT content, category_code, parent_category_code FROM ai_match_units WHERE id=:id'), {'id': unit})).one()
                assert tuple(row) == ('Legacy coffee', None, None)
        finally:
            await db.close()
    asyncio.run(verify_rollback())
