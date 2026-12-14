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
