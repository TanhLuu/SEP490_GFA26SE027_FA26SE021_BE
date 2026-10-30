"""Provider admission: requests beyond the limit wait, slots are per provider, chat goes before background work
and a busy association does not starve the others."""
import asyncio
from types import SimpleNamespace

import pytest

from app.providers.capacity import ProviderCapacity, admitted
from app.services.errors import ErrorCode, ExecutionError


def capacity(maximum=2, wait=2.0, background=2.0):
    value = ProviderCapacity(settings=SimpleNamespace(model_queue_wait_seconds=wait, model_background_wait_seconds=background))
    value.configure(maximum)
    return value


async def occupy(cap, provider, release, started=None, tenant=None, background=False, log=None, name=None):
    with admitted(tenant, background=background):
        async with cap.hold(provider):
            if log is not None:
                log.append(name)
            if started is not None:
                started.set()
            await release.wait()


def test_capacity_tc01_request_over_limit_waits_then_runs():
    async def scenario():
        cap, release = capacity(), asyncio.Event()
        holders = [asyncio.create_task(occupy(cap, 'ollama', release)) for _ in range(2)]
        await asyncio.sleep(0.01)
        third_started = asyncio.Event()
        third = asyncio.create_task(occupy(cap, 'ollama', asyncio.Event(), third_started))
        await asyncio.sleep(0.05)
        assert not third_started.is_set() and cap.waiting('ollama') == 1  # queued, not rejected
        release.set()
        await asyncio.wait_for(third_started.wait(), 1)
        third.cancel()
        await asyncio.gather(*holders, return_exceptions=True)
    asyncio.run(scenario())


def test_capacity_tc02_wait_budget_exhausted_is_busy():
    async def scenario():
        cap, release = capacity(maximum=1, wait=0.05), asyncio.Event()
        holder = asyncio.create_task(occupy(cap, 'ollama', release))
        await asyncio.sleep(0.01)
        with pytest.raises(ExecutionError) as error:
            async with cap.hold('ollama'):
                pass
        assert error.value.code == ErrorCode.BUSY and cap.waiting('ollama') == 0
        release.set()
        await holder
    asyncio.run(scenario())


def test_capacity_tc03_providers_have_separate_slots():
    async def scenario():
        cap, release = capacity(maximum=1, wait=0.05), asyncio.Event()
        holder = asyncio.create_task(occupy(cap, 'ollama-a', release))
        await asyncio.sleep(0.01)
        async with cap.hold('cloud-b'):  # another association's provider is not blocked
            pass
        release.set()
        await holder
    asyncio.run(scenario())


def test_capacity_tc04_chat_goes_before_earlier_background_work():
    async def scenario():
        cap, release, log = capacity(maximum=1), asyncio.Event(), []
        holder = asyncio.create_task(occupy(cap, 'ollama', release))
        await asyncio.sleep(0.01)
        done = asyncio.Event()
        done.set()
        background = asyncio.create_task(occupy(cap, 'ollama', done, background=True, log=log, name='analysis'))
        await asyncio.sleep(0.01)
        chat = asyncio.create_task(occupy(cap, 'ollama', done, log=log, name='chat'))
        await asyncio.sleep(0.01)
        release.set()
        await asyncio.gather(holder, background, chat)
        assert log == ['chat', 'analysis']
    asyncio.run(scenario())


def test_capacity_tc05_busy_association_does_not_starve_others():
    async def scenario():
        cap, release, log = capacity(maximum=2), asyncio.Event(), []
        holders = [asyncio.create_task(occupy(cap, 'ollama', release, tenant='A')) for _ in range(2)]
        await asyncio.sleep(0.01)
        done = asyncio.Event()
        done.set()
        a_more = asyncio.create_task(occupy(cap, 'ollama', done, tenant='A', log=log, name='A'))
        await asyncio.sleep(0.01)
        b_first = asyncio.create_task(occupy(cap, 'ollama', release, tenant='B', log=log, name='B'))
        await asyncio.sleep(0.01)
        holders[0].cancel()  # one slot frees while A still runs one request
        await asyncio.sleep(0.02)
        assert log == ['B']  # B (0 running) is served before A's earlier third request
        release.set()
        await asyncio.gather(holders[1], a_more, b_first)
        assert log == ['B', 'A']
    asyncio.run(scenario())


def test_capacity_tc06_cancelled_waiter_releases_nothing_it_did_not_hold():
    async def scenario():
        cap, release = capacity(maximum=1), asyncio.Event()
        holder = asyncio.create_task(occupy(cap, 'ollama', release))
        await asyncio.sleep(0.01)
        waiter = asyncio.create_task(occupy(cap, 'ollama', asyncio.Event()))
        await asyncio.sleep(0.01)
        waiter.cancel()
        await asyncio.gather(waiter, return_exceptions=True)
        assert cap.waiting('ollama') == 0
        release.set()
        await holder
        async with cap.hold('ollama'):  # the slot is free again, nothing leaked
            pass
    asyncio.run(scenario())


from app.providers.capacity import Share


def capacity_with(maximum, **settings):
    values = dict(model_queue_wait_seconds=2.0, model_background_wait_seconds=2.0)
    values.update(settings)
    value = ProviderCapacity(settings=SimpleNamespace(**values))
    value.configure(maximum)
    return value


async def occupy_as(cap, tenant, share, release, log=None, name=None, background=False):
    with admitted(tenant, background=background, share=share):
        async with cap.hold('ollama'):
            if log is not None:
                log.append(name)
            await release.wait()


def test_capacity_tc07_reserved_slot_never_waits_for_another_association():
    async def scenario():
        cap, release = capacity_with(3), asyncio.Event()
        cap.reservations['ollama'] = {'A': (1, 1)}
        busy = Share(max_concurrent=5)
        # B floods the server: it may only use the two general slots, A's reserved slot stays free.
        flood = [asyncio.create_task(occupy_as(cap, 'B', busy, release)) for _ in range(4)]
        await asyncio.sleep(0.02)
        assert cap.running('ollama') == 2 and cap.waiting('ollama') == 2
        started = asyncio.Event()
        a = asyncio.create_task(occupy_as(cap, 'A', Share(max_concurrent=1, reserved=1), asyncio.Event(), [], 'A'))
        await asyncio.sleep(0.02)
        assert cap.running('ollama') == 3  # A started at once on its own slot
        a.cancel()
        release.set()
        await asyncio.gather(*flood, a, return_exceptions=True)
    asyncio.run(scenario())


def test_capacity_tc08_association_cannot_exceed_its_concurrency():
    async def scenario():
        cap, release = capacity_with(4), asyncio.Event()
        own = [asyncio.create_task(occupy_as(cap, 'A', Share(max_concurrent=2), release)) for _ in range(5)]
        await asyncio.sleep(0.02)
        assert cap.running('ollama') == 2 and cap.waiting('ollama') == 3
        log = []
        b = asyncio.create_task(occupy_as(cap, 'B', Share(), asyncio.Event(), log, 'B'))
        await asyncio.sleep(0.02)
        assert log == ['B']  # free slots are not held hostage by A's backlog
        b.cancel()
        release.set()
        await asyncio.gather(*own, b, return_exceptions=True)
    asyncio.run(scenario())


def test_capacity_tc09_weight_gives_more_turns():
    async def scenario():
        cap, release, log = capacity_with(1), asyncio.Event(), []
        holder = asyncio.create_task(occupy_as(cap, 'X', Share(), release))
        await asyncio.sleep(0.01)
        done = asyncio.Event()
        done.set()
        tasks = [asyncio.create_task(occupy_as(cap, 'A', Share(max_concurrent=1, weight=2), done, log, 'A')) for _ in range(4)]
        tasks += [asyncio.create_task(occupy_as(cap, 'B', Share(max_concurrent=1), done, log, 'B')) for _ in range(4)]
        await asyncio.sleep(0.01)
        release.set()
        await asyncio.gather(holder, *tasks)
        assert log.count('A') == 4 and log.count('B') == 4
        assert log[:3].count('A') >= 2  # A (weight 2) is served at least as often early on
    asyncio.run(scenario())


def test_capacity_tc10_full_queue_is_busy_at_once():
    async def scenario():
        cap, release = capacity_with(1, model_queue_max_waiting=10, model_queue_max_waiting_per_association=2), asyncio.Event()
        holder = asyncio.create_task(occupy_as(cap, 'A', Share(max_concurrent=1), release))
        queued = [asyncio.create_task(occupy_as(cap, 'A', Share(max_concurrent=1), release)) for _ in range(2)]
        await asyncio.sleep(0.02)
        with pytest.raises(ExecutionError) as error:
            with admitted('A', share=Share(max_concurrent=1)):
                async with cap.hold('ollama'):
                    pass
        assert error.value.code == ErrorCode.BUSY
        release.set()
        await asyncio.gather(holder, *queued)
    asyncio.run(scenario())


def test_capacity_tc11_reservations_never_take_the_last_general_slot():
    cap = capacity_with(3)
    cap.reservations['ollama'] = {'A': (1, 3), 'B': (1, 2), 'C': (1, 1)}
    assert cap.effective_reservations('ollama') == {'A': 1, 'B': 1}  # C over-reserved: weight order, one slot left
    assert cap.over_reserved['ollama'] == 1
    single = capacity_with(1)
    single.reservations['ollama'] = {'A': (1, 1)}
    assert single.effective_reservations('ollama') == {}


def test_capacity_tc12_share_from_package_limits():
    from app.providers.capacity import share_from
    row = SimpleNamespace(ai_usage_limits={'analyses_per_month': 5, 'max_concurrent_requests': 1, 'reserved_slots': 2, 'priority_weight': 3})
    assert share_from(row) == Share(max_concurrent=2, reserved=2, weight=3)  # never fewer than its reservation
    assert share_from(SimpleNamespace(ai_usage_limits=None)) == Share()
    assert share_from(SimpleNamespace(ai_usage_limits={'reserved_slots': 99, 'priority_weight': 'x'})) == Share()
