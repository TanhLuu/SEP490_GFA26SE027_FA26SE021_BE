"""Model admission per model server: requests wait their turn instead of failing at once.

Slots belong to an endpoint; its provider configuration records physical capacity. Providers pointing at the same endpoint
share that limit. Every association has the same operational ceiling, independent of its purchased package.
Development may additionally cap its local Ollama endpoint.

A free slot goes to waiting chat before background work, then to the association using the fewest slots, then by
least recent service. Within one tenant a loaded model may skip ahead by up to eight positions. Each association therefore has its own queue inside the server's queue. Queues are bounded:
a full queue answers AI_BUSY at once instead of letting requests pile up, and a request that cannot start within
its wait budget fails with AI_BUSY so the caller (chat UI, job queue) can retry later. PostgreSQL advisory slots
extend the server limit across AI worker processes.
"""
import asyncio
import contextvars
import itertools
import time
import zlib
from urllib.parse import urlsplit
from contextlib import asynccontextmanager, contextmanager
from dataclasses import dataclass, field
from sqlalchemy import text
from app.core.errors import ErrorCode, ExecutionError


INTERACTIVE, BACKGROUND = 0, 1
LOCK_CLASS = 10232601
SLOTS_PER_PROVIDER = 64  # objid = provider hash * 64 + slot; a provider runs at most 16 at once


@dataclass(frozen=True)
class Share:
    """An association's operational ceiling on one model server."""
    max_concurrent: int = 2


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
    model: str | None = field(compare=False, default=None)


class _Pool:
    def __init__(self):
        self.by_tenant: dict = {}
        self.waiters: list[_Waiter] = []
        self.arrivals = itertools.count()
        self.last_model = None
        self.last_served = {}

    def remove(self, waiter):
        self.waiters.remove(waiter)
        if not any(w.tenant == waiter.tenant for w in self.waiters):
            self.last_served.pop(waiter.tenant, None)


class ProviderCapacity:
    def __init__(self, database=None, settings=None):
        self.database = database
        self._pools: dict[str, _Pool] = {}
        self._slots: dict[str, int] = {}
        self._order = itertools.count()
        self.wait_seconds = {INTERACTIVE: getattr(settings, 'model_queue_wait_seconds', 30.0),
                             BACKGROUND: getattr(settings, 'model_background_wait_seconds', 60.0)}
        self.max_waiting = getattr(settings, 'model_queue_max_waiting', 500)
        self.max_waiting_per_association = getattr(settings, 'model_queue_max_waiting_per_association', 50)
        self.default_share = Share(getattr(settings, 'model_association_default_concurrency', 2))
        self.local_ollama = (getattr(settings, 'local_ollama_url', None)
                             if getattr(settings, 'local_model_warmup_enabled', False) else None)
        self.local_maximum = getattr(settings, 'local_ollama_max_concurrency', 1)

    def configure(self, key, slots):
        """Records a server's slot count (its provider's max_concurrency); a raised limit starts waiters now."""
        if type(slots) is not int or not 1 <= slots <= 16:
            raise ExecutionError(ErrorCode.CONFIGURATION_INVALID)
        previous = self._slots.get(key)
        self._slots[key] = slots
        pool = self._pools.get(key)
        if pool is not None and previous is not None and slots > previous:
            self._dispatch(key, pool)

    def waiting(self, provider=None):
        pool = self._pools.get(provider or '')
        return len(pool.waiters) if pool else 0

    def maximum_for(self, key):
        maximum = self._slots.get(key, 0)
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

    @asynccontextmanager
    async def hold(self, provider=None, slots=None, *, head_start=0, model=None):
        key = provider or ''
        if slots is not None:
            self.configure(key, slots)
        if not self._slots.get(key):
            raise ExecutionError(ErrorCode.CONFIGURATION_INVALID)
        ticket = _admission.get()
        share = ticket.share or self.default_share
        pool = self._pools.setdefault(key, _Pool())
        deadline = time.monotonic() + max(0.0, self.wait_seconds[ticket.priority])
        await self._enter(key, pool, ticket, share, deadline, head_start, model)
        connection = None
        try:
            if self.database is not None:
                connection = await self._database_slot(key, deadline)
            yield
        finally:
            try:
                # Release the PostgreSQL slot before waking the next local caller.
                # Otherwise the caller can lose a polling interval to our own lock.
                if connection is not None:
                    await asyncio.shield(connection.close())
            finally:
                self._leave(key, pool, ticket.tenant)

    def _reject(self, reason):
        if Metrics.rejected is not None:
            Metrics.rejected.add(1, {"reason": reason})
        raise ExecutionError(ErrorCode.BUSY)

    async def _enter(self, key, pool, ticket, share, deadline, head_start, model):
        if len(pool.waiters) >= self.max_waiting:
            self._reject("server_queue_full")
        if sum(1 for w in pool.waiters if w.tenant == ticket.tenant) >= self.max_waiting_per_association:
            self._reject("association_queue_full")
        # A finite offset lets short lookups pass only a bounded number of
        # earlier arrivals. Tenant fairness and foreground priority still win.
        # Only arrivals at this provider count toward the bounded model affinity window.
        order = next(pool.arrivals)
        waiter = _Waiter((ticket.priority, order - head_start, order), ticket.tenant, share,
                         asyncio.get_running_loop().create_future(), time.monotonic(), model)
        pool.last_served.setdefault(ticket.tenant, next(self._order))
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
            pool.remove(waiter)
            waiter.future.cancel()
            self._reject("wait_timeout")

    def _abandon(self, key, pool, waiter):
        """The caller was cancelled while waiting. A slot granted in the same instant is passed on, not leaked."""
        if waiter in pool.waiters:
            pool.remove(waiter)
            waiter.future.cancel()
        elif waiter.future.done() and not waiter.future.cancelled():
            self._leave(key, pool, waiter.tenant)

    def _dispatch(self, key, pool):
        maximum = self.maximum_for(key)
        while pool.waiters and sum(pool.by_tenant.values()) < maximum:
            eligible = [w for w in pool.waiters if pool.by_tenant.get(w.tenant, 0) < w.share.max_concurrent]
            if not eligible:
                return
            # Choose the association first. With a single slot every tenant
            # has zero running jobs at release, so break ties by last grant.
            best = min(eligible, key=lambda w: (
                w.rank[0], pool.by_tenant.get(w.tenant, 0),
                pool.last_served.get(w.tenant, -1), w.rank[1:]))
            if pool.last_model and best.model != pool.last_model:
                # Reduce model swaps without letting a steady stream starve a
                # different model. Never bypass another tenant or priority.
                nearby = (w for w in eligible if w.tenant == best.tenant
                          and w.rank[0] == best.rank[0] and w.model == pool.last_model
                          and w.rank[2] <= best.rank[2] + 8)
                best = min(nearby, key=lambda w: w.rank, default=best)
            pool.last_model = best.model
            pool.last_served[best.tenant] = next(self._order)
            pool.remove(best)
            pool.by_tenant[best.tenant] = pool.by_tenant.get(best.tenant, 0) + 1
            if Metrics.wait is not None:
                Metrics.wait.record(time.monotonic() - best.queued,
                                    {"work": "chat" if best.rank[0] == INTERACTIVE else "background"})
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
           'provider_key']
