import asyncio
import json
import os
from pathlib import Path
from types import SimpleNamespace
from uuid import uuid4

import pytest
from redis.exceptions import ConnectionError

from usage_policy_helpers import PolicySettings as Settings
from app.services.redis_cache import RedisCache


class FakeRedis:
    def __init__(self):
        self.values = {}

    async def get(self, key):
        return self.values.get(key)

    async def mget(self, keys):
        return [self.values.get(key) for key in keys]

    async def set(self, key, value, nx=False, px=None):
        if not nx or key not in self.values:
            self.values[key] = value.encode() if isinstance(value, str) else value

    def pipeline(self, transaction=False):
        return self

    def hincrby(self, *args):
        return self

    def expire(self, *args):
        return self

    async def execute(self):
        return []

    async def ping(self):
        return True

    async def hgetall(self, key):
        return {}

    async def aclose(self):
        pass

    async def delete(self, key):
        self.values.pop(key, None)

    async def scan(self, cursor=0, match=None, count=None):
        import fnmatch
        return 0, [key for key in self.values if fnmatch.fnmatch(key, match)]

    async def unlink(self, *keys):
        for key in keys:
            self.values.pop(key, None)


def settings(**extra):
    return Settings(_env_file=None, AI_ENVIRONMENT='Test', AI_REDIS_CACHE_ENABLED=True,
        AI_REDIS_CACHE_URL='redis://localhost:6379/0', AI_REDIS_CONTROL_URL='redis://localhost:6380/0', **extra)


@pytest.mark.asyncio
async def test_scopes_reset_and_late_writer_are_isolated():
    data, control = FakeRedis(), FakeRedis()
    one, two = RedisCache(settings(), cache=data, control=control), RedisCache(settings(), cache=data, control=control)
    old = await one.ticket('tenant-a', 'answer', 'question')
    other = await one.ticket('tenant-b', 'answer', 'question')
    await one.put(old, {'answer': 'old'}, 60)
    await one.put(other, {'answer': 'other'}, 60)
    assert await two.get(await two.ticket('tenant-a', 'answer', 'question')) == {'answer': 'old'}
    assert await two.invalidate('tenant-a')
    await one.put(old, {'answer': 'late write'}, 60)
    assert await two.get(await two.ticket('tenant-a', 'answer', 'question')) is None
    assert await two.get(await two.ticket('tenant-b', 'answer', 'question')) == {'answer': 'other'}
    assert await one.invalidate()
    assert await two.get(await two.ticket('tenant-b', 'answer', 'question')) is None
    assert 'question' not in old.key and 'tenant-a' not in old.key


@pytest.mark.asyncio
async def test_corrupt_expired_and_oversized_payloads_fall_back():
    data, control = FakeRedis(), FakeRedis()
    cache = RedisCache(settings(), cache=data, control=control)
    ticket = await cache.ticket('a', 'history', 'private')
    for payload in (b'bad json', b'[]', b'{"version":1,"expires_at":0,"value":"old"}', b'x' * (cache.max_bytes + 1)):
        cache._retry_at = 0
        data.values[ticket.key] = payload
        assert await cache.get(ticket) is None
    cache._retry_at = 0
    await cache.put(ticket, 'x' * (cache.max_bytes + 1), 60)
    assert data.values[ticket.key] != json.dumps('x' * (cache.max_bytes + 1)).encode()


@pytest.mark.asyncio
async def test_outage_has_cooldown_and_does_not_leak_connection():
    class Broken(FakeRedis):
        async def mget(self, keys):
            raise ConnectionError('secret connection must never escape')
    cache = RedisCache(settings(), cache=FakeRedis(), control=Broken())
    assert await cache.ticket('a', 'answer', 'question') is None
    assert not cache.usable
    assert await cache.ticket('a', 'answer', 'question') is None


def test_enabled_config_requires_both_connections_and_secure_production():
    with pytest.raises(ValueError):
        Settings(_env_file=None, AI_REDIS_CACHE_ENABLED=True)
    with pytest.raises(ValueError):
        Settings(_env_file=None, AI_ENVIRONMENT='Production', AI_REDIS_CACHE_ENABLED=True,
            AI_REDIS_CACHE_URL='redis://localhost', AI_REDIS_CONTROL_URL='redis://localhost')


@pytest.mark.asyncio
async def test_real_redis_cross_instance_expiry_reset_and_cache_eviction():
    if not os.environ.get('BIZCONNECT_REDIS_TEST_ENV'):
        pytest.skip('Requires isolated Redis test credentials')
    # Test-only credential path is injected by the local/CI runner and never printed.
    values = dict(line.split('=', 1) for line in Path(os.environ['BIZCONNECT_REDIS_TEST_ENV']).read_text().splitlines() if '=' in line)
    config = Settings(_env_file=None, AI_ENVIRONMENT='Test', AI_REDIS_CACHE_ENABLED=True,
        AI_REDIS_KEY_PREFIX='test-' + uuid4().hex,
        AI_REDIS_CACHE_URL='redis://:' + values['REDIS_CACHE_PASSWORD'] + '@127.0.0.1:6379/0',
        AI_REDIS_CONTROL_URL='redis://:' + values['REDIS_CONTROL_PASSWORD'] + '@127.0.0.1:6380/0')
    one, two = RedisCache(config), RedisCache(config)
    try:
        ticket = await one.ticket('a', 'embedding', ['text', 'model-v1'])
        await one.put(ticket, [0.1, 0.2], 5)
        assert await two.get(await two.ticket('a', 'embedding', ['text', 'model-v1'])) == [0.1, 0.2]
        await one.put(ticket, [0.1, 0.2], .5)
        await asyncio.sleep(.6)
        assert await two.get(ticket) is None
        await one.put(ticket, ['old'], 60)
        await two.invalidate('a')
        await one.put(ticket, ['late'], 60)
        fresh = await two.ticket('a', 'embedding', ['text', 'model-v1'])
        assert await two.get(fresh) is None
        await two.put(fresh, ['new'], 60)
        await one.cache.delete(fresh.key)  # Disposable data evicted; generation stays in control.
        assert await two.get(fresh) is None
        status = await one.status()
        assert status['available'] and status['hits'] >= 1 and status['writes'] >= 3
        await two.put(fresh, ['purge me'], 60)
        assert await one.purge('a')
        assert not [key async for key in one.cache.scan_iter(match=one.prefix + ':data:*')]
    finally:
        # Delete only this test's randomly isolated namespace, never flush shared Redis.
        for client in (one.cache, one.control):
            async for key in client.scan_iter(match=one.prefix + ':*'):
                await client.delete(key)
        await one.close()
        await two.close()
