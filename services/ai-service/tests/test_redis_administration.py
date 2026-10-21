import os
from contextlib import asynccontextmanager
from dataclasses import replace
from datetime import timedelta
from pathlib import Path
from types import SimpleNamespace
from uuid import uuid4

import pytest
from sqlalchemy import select, func

from app.api.dependencies.service_auth import BoundaryError
from app.core.config import Settings
from app.db.base import utc_now
from app.db.session import Database
from app.models.cache_reset import AiCacheReset
from app.models.usage_policy import AiSharedAnswer
from app.services.cache_administration import CacheAdministration
from app.services.redis_cache import RedisCache
from app.services.embeddings import EmbeddingService
from test_redis_cache import FakeRedis, settings


@pytest.mark.asyncio
async def test_embedding_reuse_checks_current_model_and_tenant(monkeypatch):
    import hashlib
    import json
    from app.services import entitlement
    from app.services.model_selector import SelectedModel
    @asynccontextmanager
    async def sessions():
        yield SimpleNamespace()
    db = SimpleNamespace(sessions=sessions, redis_cache=RedisCache(settings(), cache=FakeRedis(), control=FakeRedis()))
    selected = SelectedModel(uuid4(), uuid4(), 'embedding-a', 'http://test', None, 1,
                             provider_code='local', model_code='embedding', model_kind='EMBEDDING')
    policy = SimpleNamespace(ai_models=[dict(provider_code='local', model_code='embedding')],
                             source_subscription_id=uuid4(), source_plan_version_id=uuid4())
    async def entitled(*args):
        return policy
    monkeypatch.setattr(entitlement, 'require_entitlement', entitled)
    calls = []
    async def select(*args, **kwargs):
        return selected
    async def execute(request):
        calls.append(request)
        identity = hashlib.sha256(json.dumps(dict(model=str(selected.model_id), provider=str(selected.provider_id),
            name=selected.provider_model_name, endpoint=selected.base_url, adapter=selected.adapter_type), sort_keys=True).encode()).hexdigest()
        return SimpleNamespace(status='SUCCEEDED', content='[[0.5,0.1]]', model_id=selected.model_id, embedding_identity=identity)
    execution = SimpleNamespace(database=db, settings=settings(), selector=SimpleNamespace(select=select), execute=execute)
    service, tenant = EmbeddingService(execution), uuid4()
    await service.embed_with_model(tenant, ['same question'])
    await service.embed_with_model(tenant, ['same question'])
    assert len(calls) == 1
    await service.embed_with_model(uuid4(), ['same question'])
    assert len(calls) == 2
    selected = replace(selected, provider_model_name='embedding-b')
    await service.embed_with_model(tenant, ['same question'])
    assert len(calls) == 3
    await db.redis_cache.invalidate(tenant)
    await service.embed_with_model(tenant, ['same question'])
    assert len(calls) == 4


@pytest.mark.asyncio
async def test_history_cache_is_versioned_by_count_actor_subject_and_conversation():
    from app.services.conversation_history_cache import load_history
    calls = []
    rows = [SimpleNamespace(role='ASSISTANT', content='old answer', citations=[], execution_id=uuid4()),
            SimpleNamespace(role='USER', content='old question', citations=[], execution_id=uuid4())]
    class Session:
        async def scalars(self, statement):
            calls.append(statement)
            return SimpleNamespace(all=lambda: rows)
    db = SimpleNamespace(redis_cache=RedisCache(settings(), cache=FakeRedis(), control=FakeRedis()))
    request = SimpleNamespace(tenant_id=uuid4(), conversation_id=uuid4(), external_actor_id='actor-a')
    session = Session()
    assert (await load_history(db, settings(), session, request, 'company', 2, False))[0].content == 'old answer'
    await load_history(db, settings(), session, request, 'company', 2, False)
    assert len(calls) == 1
    await load_history(db, settings(), session, request, 'company', 4, False)
    assert len(calls) == 2
    request.external_actor_id = 'actor-b'
    await load_history(db, settings(), session, request, 'company', 2, False)
    assert len(calls) == 3


@pytest.mark.asyncio
async def test_cache_reset_real_postgres_keeps_audit_is_scoped_and_idempotent():
    if os.environ.get('AI_TEST_ISOLATED_DB') != 'true':
        pytest.skip('Requires disposable PostgreSQL')
    from conftest import test_database_url, migrate
    url = test_database_url('redis_integration')
    migrate(url)
    db = Database(url)
    try:
        tenant, other, actor, identity = uuid4(), uuid4(), uuid4(), uuid4()
        keys = [uuid4().hex + uuid4().hex, uuid4().hex + uuid4().hex]
        async with db.sessions.begin() as session:
            session.add_all([AiSharedAnswer(key=key, tenant_id=scope, payload={'value': 'fixture'}, expires_at=utc_now() + timedelta(minutes=5))
                             for key, scope in zip(keys, [tenant, other])])
        body = SimpleNamespace(request_id=identity, actor_account_id=actor, tenant_id=tenant)
        admin = CacheAdministration(db)
        assert (await admin.reset(body))['duplicate'] is False
        assert (await admin.reset(body))['duplicate'] is True
        async with db.sessions() as session:
            assert await session.get(AiSharedAnswer, keys[0]) is None
            assert await session.get(AiSharedAnswer, keys[1]) is not None
            assert (await session.get(AiCacheReset, identity)).actor_account_id == actor
        with pytest.raises(BoundaryError, match='AI_CACHE_RESET_CONFLICT'):
            await admin.reset(SimpleNamespace(request_id=identity, actor_account_id=uuid4(), tenant_id=tenant))
    finally:
        await db.close()


@pytest.mark.asyncio
async def test_shared_answer_payload_cache_rechecks_durable_revision_and_expiry():
    if os.environ.get('AI_TEST_ISOLATED_DB') != 'true':
        pytest.skip('Requires disposable PostgreSQL')
    from conftest import test_database_url, migrate
    from app.services.assistant_cache import AssistantAnswerCache, CachedAnswer
    from sqlalchemy import delete
    url = test_database_url('redis_integration')
    migrate(url)
    db = Database(url)
    db.redis_cache = RedisCache(settings(), cache=FakeRedis(), control=FakeRedis())
    cache, tenant, key = AssistantAnswerCache(settings(), db), uuid4(), uuid4().hex + uuid4().hex
    try:
        await cache.save(db, key, tenant, CachedAnswer('first answer', (), 'source', 1, question='question'))
        assert (await cache.load(db, key, tenant, question='question')).content == 'first answer'
        assert (await cache.load(db, key, tenant, question='question')).content == 'first answer'
        assert await cache.load(db, key, uuid4(), question='question') is None
        assert await cache.load(db, key, tenant, question='different question') is None
        async with db.sessions.begin() as session:
            row = await session.get(AiSharedAnswer, key)
            row.payload = {**row.payload, 'content': 'replacement answer'}
        assert (await cache.load(db, key, tenant, question='question')).content == 'replacement answer'
        async with db.sessions.begin() as session:
            await session.execute(delete(AiSharedAnswer).where(AiSharedAnswer.key == key))
        assert await cache.load(db, key, tenant, question='question') is None
    finally:
        await db.close()
