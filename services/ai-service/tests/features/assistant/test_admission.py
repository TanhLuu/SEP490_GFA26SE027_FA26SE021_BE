import asyncio
from types import SimpleNamespace

from app.core.config import Settings
from app.features.assistant.admission import KEY, admit_turn


async def test_many_turns_wait_without_opening_database_connections_and_resume_after_completion():
    database = SimpleNamespace(assistant_capacity=None)
    settings = Settings()
    release = asyncio.Event()
    started = []

    async def one(index):
        async with admit_turn(database, settings, 'association'):
            started.append(index)
            await release.wait()

    tasks = [asyncio.create_task(one(index)) for index in range(50)]
    await asyncio.sleep(0.02)
    assert len(started) == 8
    assert database.assistant_capacity.database is None
    assert database.assistant_capacity.waiting(KEY) == 42
    release.set()
    await asyncio.gather(*tasks)
    assert len(started) == 50
    assert database.assistant_capacity.running(KEY) == 0


async def test_cancelled_turn_returns_its_slot_and_removes_a_queued_waiter():
    database = SimpleNamespace(assistant_capacity=None)
    settings = Settings().model_copy(update={'assistant_active_turns': 1})
    active = asyncio.Event()

    async def one():
        async with admit_turn(database, settings, 'association'):
            active.set()
            await asyncio.Event().wait()

    first = asyncio.create_task(one())
    await active.wait()
    second = asyncio.create_task(one())
    await asyncio.sleep(0.01)
    second.cancel()
    await asyncio.gather(second, return_exceptions=True)
    first.cancel()
    await asyncio.gather(first, return_exceptions=True)
    async with admit_turn(database, settings, 'association'):
        assert database.assistant_capacity.running(KEY) == 1
    assert database.assistant_capacity.running(KEY) == database.assistant_capacity.waiting(KEY) == 0


async def test_record_can_pass_a_recent_waiter_but_not_starve_an_older_one():
    database = SimpleNamespace(assistant_capacity=None)
    settings = Settings().model_copy(update={'assistant_active_turns': 1})
    started = []

    async def enter(index, message):
        async with admit_turn(database, settings, 'tenant', message):
            started.append(index)

    async with admit_turn(database, settings, 'tenant'):
        tasks = [asyncio.create_task(enter(i, text)) for i, text in enumerate((
            'Tóm tắt quy chế', 'Giải thích chương 1', 'Phiếu AB230 ở đâu?', 'Phiếu AB231 ở đâu?'))]
        await asyncio.sleep(0)
        assert database.assistant_capacity.waiting(KEY) == 4
    await asyncio.gather(*tasks)
    assert started == [0, 2, 1, 3]
