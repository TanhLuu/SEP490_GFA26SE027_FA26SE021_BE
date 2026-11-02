"""Model admission per model server: requests wait their turn instead of failing at once.

Slots belong to a model server (its endpoint), because every association may run on a different provider and
model while several providers may point at the same GPU. ``model_max_concurrency`` (SA policy) is the number of
requests one server runs at once. Development may additionally cap its local Ollama endpoint at the physical
``OLLAMA_NUM_PARALLEL`` value; that ceiling does not change purchased quotas or other endpoints.

What an association bought (package quotas, see ``Share``):

* ``reserved_slots`` are kept free for it alone, so it never waits for another association. Reservations on one
  server never take its last general slot: the ones that would are not honoured (highest weight first) and are
  reported as over-reserved.
* ``max_concurrent_requests`` bounds how many of its requests run at once, so one association sending fifty
  requests cannot take every slot.
* ``priority_weight`` is its share of the general slots: an association with weight 2 gets about twice the turns
  of one with weight 1 while both are waiting.

A free slot goes to waiting chat before background work, then to the association using the fewest slots for its
weight, then to the earliest arrival. Each association therefore has its own queue inside the server's queue.
Queues are bounded: a full queue answers AI_BUSY at once instead of letting requests pile up, and a request that
cannot start within its wait budget fails with AI_BUSY so the caller (chat UI, job queue) can retry later.
PostgreSQL advisory slots extend the server limit across AI worker processes.
"""
import asyncio
import contextvars
import itertools
import logging
import time
import zlib
from urllib.parse import urlsplit
from contextlib import asynccontextmanager, contextmanager
from dataclasses import dataclass, field
from sqlalchemy import text
from app.services.errors import ErrorCode, ExecutionError

log = logging.getLogger(__name__)

INTERACTIVE, BACKGROUND = 0, 1
LOCK_CLASS = 10232601
SLOTS_PER_PROVIDER = 64  # objid = provider hash * 64 + slot; model_max_concurrency is at most 16
RESERVATION_REFRESH_SECONDS = 30.0


@dataclass(frozen=True)
class Share:
    """An association's purchased share of one model server."""
    max_concurrent: int = 2
    reserved: int = 0
    weight: int = 1


def share_from(projection, default_max_concurrent=2) -> Share:
    """Reads the share from an entitlement projection; anything missing or invalid keeps the defaults."""
    limits = getattr(projection, "ai_usage_limits", None) or {}

    def bounded(name, low, high, default):
        value = limits.get(name) if isinstance(limits, dict) else None
        return value if type(value) is int and low <= value <= high else default

    reserved = bounded("reserved_slots", 0, 16, 0)
    return Share(max(bounded("max_concurrent_requests", 1, 16, default_max_concurrent), reserved, 1),
                 reserved, bounded("priority_weight", 1, 10, 1))


@dataclass(frozen=True)
class Admission:
    tenant: object = None
    priority: int = INTERACTIVE
    share: Share | None = None


_admission = contextvars.ContextVar('model_admission', default=Admission())


@contextmanager
def admitted(tenant=None, *, background=False, share=None):
    """Tags model calls made inside the block. Background stays background for nested calls (an indexing job
    embedding chunks), and an outer association and share are kept when the inner caller does not know them."""
    current = _admission.get()
    token = _admission.set(Admission(tenant if tenant is not None else current.tenant,
                                     BACKGROUND if background or current.priority == BACKGROUND else INTERACTIVE,
                                     share if share is not None else current.share))
    try:
        yield
    finally:
        _admission.reset(token)


class Metrics:
    """Bound by app.observability when metrics are enabled. No association, account or endpoint identity."""
    wait = None  # histogram, seconds a request waited for its slot
    rejected = None  # counter of AI_BUSY answers by reason


@dataclass(order=True)
class _Waiter:
    rank: tuple
    tenant: object = field(compare=False)
    share: Share = field(compare=False)
    future: asyncio.Future = field(compare=False)
    queued: float = field(compare=False, default=0.0)


class _Pool:
    def __init__(self):
        self.by_tenant: dict = {}
        self.waiters: list[_Waiter] = []


class ProviderCapacity:
    def __init__(self, database=None, settings=None):
        self.database = database
        self._maximum = None
        self._pools: dict[str, _Pool] = {}
        self._order = itertools.count()
        self.wait_seconds = {INTERACTIVE: getattr(settings, 'model_queue_wait_seconds', 30.0),
                             BACKGROUND: getattr(settings, 'model_background_wait_seconds', 60.0)}
        self.max_waiting = getattr(settings, 'model_queue_max_waiting', 500)
        self.max_waiting_per_association = getattr(settings, 'model_queue_max_waiting_per_association', 50)
        self.default_share = Share(getattr(settings, 'model_association_default_concurrency', 2))
        self.local_ollama = (getattr(settings, 'local_ollama_url', None)
                             if getattr(settings, 'local_model_warmup_enabled', False) else None)
        self.local_maximum = getattr(settings, 'local_ollama_max_concurrency', 1)
        # endpoint key -> {tenant: reserved slots}, from the current entitlements (refresh_reservations)
        self.reservations: dict[str, dict] = {}
        self._refreshed = 0.0
        self.over_reserved: dict[str, int] = {}

    def configure(self, maximum):
        if type(maximum) is not int or maximum <= 0:
            raise ExecutionError(ErrorCode.POLICY_NOT_CONFIGURED)
        changed = self._maximum is not None and maximum > self._maximum
        self._maximum = maximum
        if changed:
            for key, pool in self._pools.items():
                self._dispatch(key, pool)

    def waiting(self, provider=None):
        pool = self._pools.get(provider or '')
        return len(pool.waiters) if pool else 0

    def maximum_for(self, key):
        maximum = self._maximum or 0
        if self.local_ollama:
            try:
                def origin(value):
                    url = urlsplit(value)
                    host = 'loopback' if url.hostname in {'localhost', '127.0.0.1', '::1'} else url.hostname
                    return url.scheme, host, url.port or (443 if url.scheme == 'https' else 80)
                if origin(key) == origin(self.local_ollama):
                    return min(maximum, self.local_maximum)
            except ValueError:
                pass
        return maximum

    def running(self, provider=None):
        pool = self._pools.get(provider or '')
        return sum(pool.by_tenant.values()) if pool else 0

    def effective_reservations(self, key):
        """Reservations honoured on one server: never its last general slot; highest weight first."""
        wanted = self.reservations.get(key, {})
        budget = self.maximum_for(key) - 1
        granted, refused = {}, 0
        for tenant, slots in sorted(wanted.items(), key=lambda item: (-item[1][1], str(item[0]))):
            reserved = slots[0]
            if reserved <= 0:
                continue
            if reserved <= budget:
                granted[tenant] = reserved
                budget -= reserved
            else:
                refused += reserved
        if refused and self.over_reserved.get(key) != refused:
            log.warning("model_server_over_reserved refused_slots=%d", refused)
        self.over_reserved[key] = refused
        return granted

    async def refresh_reservations(self, database=None):
        """Reloads which associations hold reserved slots on which model server (at most every 30 seconds)."""
        database = database or self.database
        if database is None or getattr(database, 'sessions', None) is None:
            return
        if time.monotonic() - self._refreshed < RESERVATION_REFRESH_SECONDS:
            return
        self._refreshed = time.monotonic()
        from app.db.tenancy import system_scope
        try:
            with system_scope():
                async with database.sessions() as session:
                    providers = dict((await session.execute(text("SELECT code, base_url FROM ai_providers"))).all())
                    rows = (await session.execute(text(
                        "SELECT tenant_id, ai_models, ai_usage_limits FROM ai_entitlement_projections"
                        " WHERE capability_code = 'AI_ACCESS' AND is_entitled AND effective_until > now()"))).all()
        except Exception:  # Admission keeps the last known reservations; the next refresh retries.
            self._refreshed = 0.0
            return
        reservations: dict[str, dict] = {}
        for tenant, models, limits in rows:
            share = share_from(type('P', (), {'ai_usage_limits': limits})(), self.default_share.max_concurrent)
            if share.reserved <= 0:
                continue
            for key in {provider_key(type('S', (), {'base_url': providers.get(m.get('provider_code'))})())
                        for m in (models or []) if isinstance(m, dict) and providers.get(m.get('provider_code'))}:
                reservations.setdefault(key, {})[tenant] = (share.reserved, share.weight)
        self.reservations = reservations

    @asynccontextmanager
    async def hold(self, provider=None):
        if self._maximum is None:
            raise ExecutionError(ErrorCode.POLICY_NOT_CONFIGURED)
        ticket = _admission.get()
        share = ticket.share or self.default_share
        key = provider or ''
        if ticket.tenant is not None and share.reserved:
            # A just-bought reservation counts before the next refresh.
            self.reservations.setdefault(key, {})[ticket.tenant] = (share.reserved, share.weight)
        pool = self._pools.setdefault(key, _Pool())
        deadline = time.monotonic() + max(0.0, self.wait_seconds[ticket.priority])
        await self._enter(key, pool, ticket, share, deadline)
        connection = None
        try:
            if self.database is not None:
                connection = await self._database_slot(key, deadline)
            yield
        finally:
            self._leave(key, pool, ticket.tenant)
            if connection is not None:
                await asyncio.shield(connection.close())  # NullPool releases every session lock.

    def _reject(self, reason):
        if Metrics.rejected is not None:
            Metrics.rejected.add(1, {"reason": reason})
        raise ExecutionError(ErrorCode.BUSY)

    async def _enter(self, key, pool, ticket, share, deadline):
        if len(pool.waiters) >= self.max_waiting:
            self._reject("server_queue_full")
        if sum(1 for w in pool.waiters if w.tenant == ticket.tenant) >= self.max_waiting_per_association:
            self._reject("association_queue_full")
        waiter = _Waiter((ticket.priority, next(self._order)), ticket.tenant, share,
                         asyncio.get_running_loop().create_future(), time.monotonic())
        pool.waiters.append(waiter)
        self._dispatch(key, pool)
        if waiter.future.done():
            return
        try:
            done, _ = await asyncio.wait({waiter.future}, timeout=max(0.0, deadline - time.monotonic()))
        except BaseException:
            self._abandon(key, pool, waiter)
            raise
        if not done:
            if waiter.future.done():  # granted in the same instant: keep the slot
                return
            pool.waiters.remove(waiter)
            waiter.future.cancel()
            self._reject("wait_timeout")

    def _abandon(self, key, pool, waiter):
        """The caller was cancelled while waiting. A slot granted in the same instant is passed on, not leaked."""
        if waiter in pool.waiters:
            pool.waiters.remove(waiter)
            waiter.future.cancel()
        elif waiter.future.done() and not waiter.future.cancelled():
            self._leave(key, pool, waiter.tenant)

    def _slot_for(self, pool, waiter, reserved, maximum=None):
        """'reserved', 'general' or None (must keep waiting) for this waiter right now."""
        running = pool.by_tenant.get(waiter.tenant, 0)
        if running >= waiter.share.max_concurrent:
            return None
        if running < reserved.get(waiter.tenant, 0):
            return 'reserved'
        general = (self._maximum if maximum is None else maximum) - sum(reserved.values())
        general_used = sum(max(0, count - reserved.get(tenant, 0)) for tenant, count in pool.by_tenant.items())
        return 'general' if general_used < general else None

    def _dispatch(self, key, pool):
        reserved = self.effective_reservations(key)
        maximum = self.maximum_for(key)
        while pool.waiters and sum(pool.by_tenant.values()) < maximum:
            eligible = [(w, slot) for w in pool.waiters if (slot := self._slot_for(pool, w, reserved, maximum))]
            if not eligible:
                return
            # Chat first, then the association using the fewest slots for its weight, then arrival order.
            best, slot = min(eligible, key=lambda item: (item[0].rank[0],
                pool.by_tenant.get(item[0].tenant, 0) / item[0].share.weight, item[0].rank[1]))
            pool.waiters.remove(best)
            pool.by_tenant[best.tenant] = pool.by_tenant.get(best.tenant, 0) + 1
            if Metrics.wait is not None:
                Metrics.wait.record(time.monotonic() - best.queued,
                                    {"work": "chat" if best.rank[0] == INTERACTIVE else "background", "slot": slot})
            best.future.set_result(True)

    def _leave(self, key, pool, tenant):
        left = pool.by_tenant.get(tenant, 1) - 1
        if left:
            pool.by_tenant[tenant] = left
        else:
            pool.by_tenant.pop(tenant, None)
        self._dispatch(key, pool)

    async def _database_slot(self, provider, deadline):
        """The same per-server limit across AI worker processes; polls until a slot frees or the budget ends."""
        base = (zlib.crc32(provider.encode()) % (1 << 24)) * SLOTS_PER_PROVIDER
        connection = await self.database.conversation_locks.connect()
        try:
            while True:
                for slot in range(self.maximum_for(provider)):
                    acquired = await connection.scalar(text('SELECT pg_try_advisory_lock(:class, :slot)'),
                                                       {'class': LOCK_CLASS, 'slot': base + slot})
                    await connection.commit()
                    if acquired:
                        return connection
                if time.monotonic() >= deadline:
                    self._reject("wait_timeout")
                await asyncio.sleep(0.2)
        except BaseException:
            await asyncio.shield(connection.close())
            raise


def provider_key(selection):
    """Slots belong to the model server: providers registered separately for the same endpoint (one Ollama GPU
    shared by several associations) share them, whatever association or model sent the request."""
    return (getattr(selection, "base_url", None) or getattr(selection, "provider_code", None) or "").strip().rstrip("/").lower()


__all__ = ['Admission', 'BACKGROUND', 'INTERACTIVE', 'Metrics', 'ProviderCapacity', 'Share', 'admitted',
           'provider_key', 'share_from']
