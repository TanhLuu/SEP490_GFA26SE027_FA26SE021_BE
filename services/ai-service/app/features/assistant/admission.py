"""Wait before acquiring conversation/cache DB locks, rather than exhausting PostgreSQL connections."""
from contextlib import asynccontextmanager

from app.providers.capacity import ProviderCapacity, Share, admitted

KEY = 'assistant-workflows'


@asynccontextmanager
async def admit_turn(database, settings, tenant):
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
    with admitted(tenant, share=Share(settings.assistant_active_turns)):
        async with capacity.hold(KEY, settings.assistant_active_turns):
            yield
