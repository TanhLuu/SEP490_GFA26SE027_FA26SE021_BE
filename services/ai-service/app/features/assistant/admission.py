"""Wait before acquiring conversation/cache DB locks, rather than exhausting PostgreSQL connections."""
from contextlib import asynccontextmanager

from app.providers.capacity import ProviderCapacity, Share, admitted

KEY = 'assistant-workflows'


@asynccontextmanager
async def admit_turn(database, settings, tenant, message=None):
    if database is None or tenant is None:
        yield
        return
    capacity = getattr(database, 'assistant_capacity', None)
    if capacity is None:
        queue = settings.model_copy(update={'model_queue_wait_seconds': 90,
            'model_background_wait_seconds': 90, 'model_queue_max_waiting': 64,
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
