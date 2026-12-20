import asyncio

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.providers.capacity import ProviderCapacity, Share, admitted

SERVER = "http://ollama:11434/v1"


async def run(capacity, tenant, started, release, slots=2, share=Share(4)):
    with admitted(tenant, share=share):
        async with capacity.hold(SERVER, slots):
            started.append(tenant)
            await release.wait()


class TestModelAdmission:
    async def test_the_provider_slots_bound_requests_running_on_its_server(self):
        capacity, started, release = ProviderCapacity(), [], asyncio.Event()

        tasks = [asyncio.create_task(run(capacity, tenant, started, release)) for tenant in ("a", "b", "c")]
        await asyncio.sleep(0.01)

        assert (len(started), capacity.waiting(SERVER)) == (2, 1)
        release.set()
        await asyncio.gather(*tasks)
        assert len(started) == 3

    async def test_an_association_never_runs_more_than_its_package_allows(self):
        capacity, started, release = ProviderCapacity(), [], asyncio.Event()

        tasks = [asyncio.create_task(run(capacity, "a", started, release, slots=4, share=Share(1))) for _ in range(2)]
        await asyncio.sleep(0.01)

        assert (len(started), capacity.waiting(SERVER)) == (1, 1)
        release.set()
        await asyncio.gather(*tasks)

    async def test_a_provider_without_slots_is_not_configured(self):
        with pytest.raises(ExecutionError) as error:
            async with ProviderCapacity().hold(SERVER):
                pass
        assert error.value.code == ErrorCode.CONFIGURATION_INVALID


async def test_database_slot_released_before_next_local_grant_even_on_close_error(monkeypatch):
    capacity = ProviderCapacity(database=object())
    running_on_close = []

    class Connection:
        async def close(self):
            running_on_close.append(capacity.running(SERVER))
            raise RuntimeError('disconnect')

    async def acquire(provider, deadline):
        return Connection()

    monkeypatch.setattr(capacity, '_database_slot', acquire)
    with pytest.raises(RuntimeError, match='disconnect'):
        async with capacity.hold(SERVER, 1):
            pass
    assert running_on_close == [1]
    assert capacity.running(SERVER) == 0


@pytest.mark.asyncio
async def test_round_robin_beats_model_affinity_and_limits_overtaking():
    capacity = ProviderCapacity()
    started = []

    async def submit(tenant, model):
        with admitted(tenant):
            async with capacity.hold(SERVER, 1, model=model):
                started.append((tenant, model))

    async with capacity.hold(SERVER, 1, model="chat"):
        jobs = [asyncio.create_task(submit("A", "embed"))]
        jobs.extend(asyncio.create_task(submit("A", "chat")) for _ in range(12))
        jobs.append(asyncio.create_task(submit("B", "chat")))
        await asyncio.sleep(0)
        assert capacity.waiting(SERVER) == 14
    await asyncio.gather(*jobs)
    assert started[:2] == [("A", "chat"), ("B", "chat")]
    assert started.index(("A", "embed")) == 9
    assert not capacity.waiting(SERVER)


@pytest.mark.asyncio
async def test_cancelled_tenant_does_not_keep_queue_state():
    capacity = ProviderCapacity()
    async with capacity.hold(SERVER, 1):
        job = asyncio.create_task(run(capacity, "A", [], asyncio.Event(), slots=1))
        await asyncio.sleep(0)
        job.cancel()
        with pytest.raises(asyncio.CancelledError):
            await job
    assert capacity._pools[SERVER].last_served == {}
    assert capacity.running(SERVER) == 0
