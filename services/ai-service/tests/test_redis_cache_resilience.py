"""AI Redis cache with an unreachable or recovering Redis: fall back to the source, skip Redis during the cooldown
and let exactly one caller probe it afterwards."""
import asyncio
from types import SimpleNamespace

import pytest
from redis.exceptions import ConnectionError as RedisConnectionError

from app.core.cache import redis_cache
from app.core.cache.redis_cache import RedisCache


class FakeRedis:
    def __init__(self):
        self.down = True
        self.calls = 0
        self.values = {}

    async def _hit(self):
        self.calls += 1
        await asyncio.sleep(0.01)
        if self.down:
            raise RedisConnectionError('down')

    async def mget(self, keys):
        await self._hit()
        return [self.values.get(k) for k in keys]

    async def set(self, key, value, nx=False, px=None):
        await self._hit()
        if not (nx and key in self.values):
            self.values[key] = value.encode() if isinstance(value, str) else value

    async def get(self, key):
        await self._hit()
        return self.values.get(key)

    async def delete(self, key):
        self.values.pop(key, None)


def make_cache(redis):
    settings = SimpleNamespace(redis_cache_enabled=True, redis_key_prefix='t', environment='Test',
                               redis_timeout_seconds=0.2, redis_failure_cooldown_seconds=5, redis_max_value_bytes=4096)
    return RedisCache(settings, cache=redis, control=redis)


@pytest.fixture
def clock(monkeypatch):
    now = [1000.0]
    monkeypatch.setattr(redis_cache.time, 'monotonic', lambda: now[0])
    return now


def test_redis_tc07_outage_returns_no_ticket_and_starts_cooldown(clock):
    redis = FakeRedis()
    cache = make_cache(redis)
    assert asyncio.run(cache.ticket('tenant', 'answer', {'q': 1})) is None
    assert not cache.usable
    calls = redis.calls
    assert asyncio.run(cache.ticket('tenant', 'answer', {'q': 1})) is None
    assert redis.calls == calls  # cooldown: Redis is not contacted again


def test_redis_tc08_only_one_caller_probes_after_cooldown(clock):
    redis = FakeRedis()
    cache = make_cache(redis)
    asyncio.run(cache.ticket('tenant', 'answer', {'q': 1}))
    clock[0] += 6  # cooldown over, Redis still down
    calls = redis.calls

    async def burst():
        return await asyncio.gather(*(cache.ticket('tenant', 'answer', {'q': i}) for i in range(5)))

    assert asyncio.run(burst()) == [None] * 5
    assert redis.calls - calls == 1


def test_redis_tc09_successful_probe_restores_cache(clock):
    redis = FakeRedis()
    cache = make_cache(redis)
    asyncio.run(cache.ticket('tenant', 'answer', {'q': 1}))
    clock[0] += 6
    redis.down = False

    async def roundtrip():
        ticket = await cache.ticket('tenant', 'answer', {'q': 1})
        await cache.put(ticket, {'text': 'ok'}, 60)
        return ticket, await cache.get(await cache.ticket('tenant', 'answer', {'q': 1}))

    ticket, value = asyncio.run(roundtrip())
    assert ticket is not None and value == {'text': 'ok'}
    assert cache.usable and cache._retry_at == 0.0
