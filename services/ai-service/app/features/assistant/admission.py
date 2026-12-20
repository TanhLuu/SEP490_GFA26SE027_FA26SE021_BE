"""Wait before acquiring conversation/cache DB locks, rather than exhausting PostgreSQL connections."""
import asyncio
from contextlib import asynccontextmanager

from app.providers.capacity import ProviderCapacity, Share, admitted

KEY = 'assistant-workflows'


async def search_batch(database, tenant, search):
    """Finish a burst of embedding calls before contending for the chat model.

    No text or result is shared. Only wait for searches already in flight for
    this tenant, with no model slot held. Subsequent arrivals cannot extend
    the deadline and cancellation never cancels another user's search.
    """
    capacity = getattr(database, 'assistant_capacity', None)
    if capacity is None or capacity.running(KEY) < 3:
        return await search
    groups = getattr(database, '_assistant_searches', None)
    if groups is None:
        database._assistant_searches = groups = {}
    group = groups.setdefault(tenant, set())
    loop = asyncio.get_running_loop()
    done = loop.create_future()
    group.add(done)
    started = loop.time()
    try:
        result = await search
        # Empty results still need fallback retrieval. Let that start before
        # other requests switch the provider from embeddings to generation.
        if not result:
            return result
        # An exact row can finish synchronously before peers even enter the
        # search stage. Allow just that first caller a brief collection window.
        if len(group) == 1 and loop.time() - started < 0.01:
            await asyncio.sleep(0.25)
    finally:
        group.remove(done)
        done.set_result(None)
        if not group:
            groups.pop(tenant, None)
    if group:
        # Under load, each search can need two consecutive embedding batches.
        # Only extend the grace period for a genuine backlog. Slow stragglers
        # cannot reset the budget, and a cancelled peer releases us immediately.
        peers = tuple(group)
        budget = min(8.0, 3.0 + max(0, len(peers) - 1))
        await asyncio.wait(peers, timeout=budget)
    return result


@asynccontextmanager
async def admit_turn(database, settings, tenant, message=None):
    if database is None or tenant is None:
        yield
        return
    capacity = getattr(database, 'assistant_capacity', None)
    if capacity is None:
        # A burst of independent translations can fill the queue longer than
        # a cached lookup. Reserve at least one third of the workflow for work.
        wait = min(120, settings.document_workflow_timeout_seconds * 2 / 3)
        queue = settings.model_copy(update={'model_queue_wait_seconds': wait,
            'model_background_wait_seconds': wait, 'model_queue_max_waiting': 64,
            'model_queue_max_waiting_per_association': 50, 'local_model_warmup_enabled': False})
        # Deliberately no database argument: queued turns hold no PostgreSQL connections.
        database.assistant_capacity = capacity = ProviderCapacity(settings=queue)
    from app.features.assistant.lookup_evidence import record_key
    # Rank only short explicit record lookups, without logging text or bypassing
    # validation, queue bounds, conversation ownership or model admission.
    quick = isinstance(message, str) and len(message) <= 200 and record_key(message)
    slots = settings.assistant_active_turns
    with admitted(tenant, share=Share(slots)):
        async with capacity.hold(KEY, slots, head_start=2 * slots if quick else 0):
            yield
