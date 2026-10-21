"""Disposable, scoped cache. PostgreSQL remains authoritative for permissions and accounting.

Generation markers live on the non-evicting control connection. Cache resets rotate
markers instead of scanning keys, so an old in-flight writer cannot repopulate a reset.
No caller-controlled Redis keys, connection strings or raw prompts are logged.
"""
import asyncio
import hashlib
import json
import logging
import time
from dataclasses import dataclass
from uuid import uuid4

from redis.asyncio import Redis
from redis.backoff import NoBackoff
from redis.exceptions import RedisError
from redis.retry import Retry

log = logging.getLogger(__name__)


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(',', ':'), default=str).encode()).hexdigest()


@dataclass(frozen=True)
class CacheTicket:
    scope: str
    feature: str
    key: str
    generation: str


class RedisCache:
    FEATURES = frozenset({'answer', 'embedding', 'history', 'matching'})

    def __init__(self, settings, *, cache=None, control=None):
        self.enabled = settings.redis_cache_enabled
        self.prefix = f'{settings.redis_key_prefix}:{settings.environment.lower()}:ai:v1'
        self.timeout = settings.redis_timeout_seconds
        self.cooldown = settings.redis_failure_cooldown_seconds
        self.max_bytes = settings.redis_max_value_bytes
        self._retry_at = 0.0
        self._local = dict(hits=0, misses=0, writes=0, errors=0)
        self.cache = cache
        self.control = control
        if self.enabled and cache is None:
            options = dict(socket_connect_timeout=self.timeout, socket_timeout=self.timeout,
                max_connections=32, decode_responses=False, retry=Retry(NoBackoff(), 0))
            self.cache = Redis.from_url(settings.redis_cache_url.get_secret_value(), **options)
            self.control = Redis.from_url(settings.redis_control_url.get_secret_value(), **options)

    @property
    def usable(self):
        return self.enabled and time.monotonic() >= self._retry_at

    def failed(self):
        self._local['errors'] += 1
        self._retry_at = time.monotonic() + self.cooldown
        log.warning('redis_cache_unavailable fallback=source')

    async def _generation(self, scope):
        keys = [f'{self.prefix}:generation:all', f'{self.prefix}:generation:{scope}']
        values = await self.control.mget(keys)
        for index, value in enumerate(values):
            if value is None:
                await self.control.set(keys[index], uuid4().hex, nx=True)
                values[index] = await self.control.get(keys[index])
        if any(value is None for value in values):
            raise ValueError('Generation missing')
        return digest([value.decode() if isinstance(value, bytes) else value for value in values])

    async def ticket(self, tenant, feature, identity):
        if not self.usable:
            return None
        if feature not in self.FEATURES:
            raise ValueError('Unsupported cache feature')
        # Symbolic tenant scope is hashed as well, bounding every key length.
        scope = digest(str(tenant))
        try:
            async with asyncio.timeout(self.timeout * 3):
                generation = await self._generation(scope)
                return CacheTicket(scope, feature, f'{self.prefix}:data:{scope}:{generation}:{feature}:{digest(identity)}', generation)
        except (RedisError, OSError, TimeoutError, ValueError):
            self.failed()
            return None

    async def _count(self, scope, name):
        self._local[name] += 1
        try:
            async with asyncio.timeout(self.timeout):
                pipe = self.control.pipeline(transaction=False)
                for identity in ('all', scope):
                    key = f'{self.prefix}:metrics:{identity}'
                    pipe.hincrby(key, name, 1)
                    pipe.expire(key, 2592000)
                await pipe.execute()
        except (RedisError, OSError, TimeoutError):
            pass  # Metrics cannot change the request outcome.

    async def get(self, ticket):
        if ticket is None or not self.usable:
            return None
        try:
            async with asyncio.timeout(self.timeout):
                raw = await self.cache.get(ticket.key)
            if raw is None:
                await self._count(ticket.scope, 'misses')
                return None
            if len(raw) > self.max_bytes:
                return None
            envelope = json.loads(raw)
            if envelope.get('version') != 1 or envelope.get('expires_at', 0) <= time.time():
                return None
            await self._count(ticket.scope, 'hits')
            return envelope['value']
        except (RedisError, OSError, TimeoutError, ValueError, TypeError, KeyError, AttributeError):
            self.failed()
            return None

    async def put(self, ticket, value, seconds):
        if ticket is None or not self.usable or seconds <= 0:
            return
        try:
            raw = json.dumps(dict(version=1, expires_at=time.time() + seconds, value=value),
                             separators=(',', ':'), allow_nan=False, default=str).encode()
            if len(raw) > self.max_bytes:
                return
            async with asyncio.timeout(self.timeout * 3):
                if await self._generation(ticket.scope) != ticket.generation:
                    return
                await self.cache.set(ticket.key, raw, px=max(1, int(seconds * 1000)))
                if await self._generation(ticket.scope) != ticket.generation:
                    await self.cache.delete(ticket.key)
            await self._count(ticket.scope, 'writes')
        except (RedisError, OSError, TimeoutError, ValueError, TypeError):
            self.failed()

    async def invalidate(self, tenant=None):
        if not self.enabled:
            return False
        scope = 'all' if tenant is None else digest(str(tenant))
        try:
            async with asyncio.timeout(self.timeout):
                await self.control.set(f'{self.prefix}:generation:{scope}', uuid4().hex)
            self._retry_at = 0
            return True
        except (RedisError, OSError, TimeoutError):
            self.failed()
            return False

    async def purge(self, tenant):
        """Document deletion physically clears this tenant's derived payloads, not just their generation.

        Failed cleanup is retryable; the authoritative tombstone already prevents serving the document.
        Writers check their generation before and after publication so a late request drops its old key.
        """
        if not self.enabled:
            return True
        if not await self.invalidate(tenant):
            return False
        try:
            async with asyncio.timeout(max(2, self.timeout * 8)):
                cursor = 0
                while True:
                    cursor, keys = await self.cache.scan(cursor=cursor,
                        match=f'{self.prefix}:data:{digest(str(tenant))}:*', count=256)
                    if keys:
                        await self.cache.unlink(*keys)
                    if cursor == 0:
                        return True
        except (RedisError, OSError, TimeoutError):
            self.failed()
            return False
    async def status(self, tenant=None):
        scope = 'all' if tenant is None else digest(str(tenant))
        counters = dict(hits=0, misses=0, writes=0, errors=0)
        available = False
        if self.enabled:
            try:
                async with asyncio.timeout(self.timeout * 2):
                    await asyncio.gather(self.cache.ping(), self.control.ping())
                    values = await self.control.hgetall(f'{self.prefix}:metrics:{scope}')
                counters.update({(key.decode() if isinstance(key, bytes) else key): int(value)
                    for key, value in values.items() if (key.decode() if isinstance(key, bytes) else key) in counters})
                available = True
            except (RedisError, OSError, TimeoutError, ValueError):
                pass
        return dict(enabled=self.enabled, available=available, **counters,
                    process_errors=self._local['errors'], statistics_scope='all' if tenant is None else 'tenant')

    async def close(self):
        for client in (self.cache, self.control):
            if client is not None:
                try:
                    async with asyncio.timeout(self.timeout):
                        await client.aclose()
                except (RedisError, OSError, TimeoutError):
                    pass


def cache_for(database):
    # Test doubles and standalone tools need not configure a cache.
    return getattr(database, 'redis_cache', None)
