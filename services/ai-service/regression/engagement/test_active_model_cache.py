"""The active classifier is loaded and validated once, and reloaded only when the active model or its threshold changes."""
from contextlib import asynccontextmanager
from types import SimpleNamespace
from uuid import uuid4

import pytest

from app.features.engagement import renewal_registry
from app.features.engagement.renewal_training import train
from app.features.engagement.synthetic_cohort import generate


@pytest.fixture(scope="module")
def trained():
    return train(generate(300, seed=7), synthetic=True, seed=7)


class _Result:
    def __init__(self, value):
        self.value = value

    def one_or_none(self):
        return self.value

    def scalar_one_or_none(self):
        return self.value


class FakeDatabase:
    """Answers the identity query and the full-row query; counts how often the full row (the coefficients) is loaded."""

    def __init__(self, row):
        self.row, self.full_loads = row, 0

    @asynccontextmanager
    async def sessions(self):
        database = self

        class Session:
            async def execute(self, statement):
                if database.row is None:
                    return _Result(None)
                if len(statement.selected_columns) == 4:  # the identity query
                    row = database.row
                    return _Result(SimpleNamespace(id=row.id, model_version=row.model_version,
                                                   trained_threshold=row.trained_threshold, manual_threshold=row.manual_threshold))
                database.full_loads += 1
                return _Result(SimpleNamespace(**vars(database.row)))
        yield Session()


def model(result, **overrides):
    values = dict(id=uuid4(), model_version=result.model_version, trained_threshold=result.threshold,
                  manual_threshold=None, model_artifact=result.model_artifact)
    return SimpleNamespace(**{**values, **overrides})


@pytest.fixture(autouse=True)
def empty_cache(monkeypatch):
    monkeypatch.setattr(renewal_registry, "_active_cache", None)


async def test_mismatched_feature_version_never_enters_cache(trained):
    database = FakeDatabase(model(trained, model_artifact={**trained.model_artifact,"feature_version":"wrong-version"}))
    with pytest.raises(ValueError, match="Unsupported feature"):
        await renewal_registry.active(database)
    assert renewal_registry._active_cache is None


async def test_coefficients_are_loaded_once_while_the_model_stays_active(trained):
    database = FakeDatabase(model(trained))

    first = await renewal_registry.active(database)
    second = await renewal_registry.active(database)

    assert second is first
    assert database.full_loads == 1


async def test_a_new_threshold_or_another_active_model_is_picked_up(trained):
    database = FakeDatabase(model(trained))
    await renewal_registry.active(database)

    database.row.manual_threshold = 0.42
    assert (await renewal_registry.active(database)).manual_threshold == 0.42

    database.row = model(trained, model_version="renewal-next")
    assert (await renewal_registry.active(database)).model_version == "renewal-next"
    assert database.full_loads == 3


async def test_no_active_model_and_an_invalid_artifact_are_never_kept(trained):
    database = FakeDatabase(None)
    assert await renewal_registry.active(database) is None

    database.row = model(trained, model_artifact={})
    for _ in range(2):
        with pytest.raises(ValueError):
            await renewal_registry.active(database)
    assert database.full_loads == 2
