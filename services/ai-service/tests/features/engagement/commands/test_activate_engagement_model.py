from uuid import uuid4

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement import handlers
from app.features.engagement.commands import ActivateEngagementModelCommand
from tests.common.engagement import FakeRegistry, model_row


def activate(model_id):
    return handlers.ActivateEngagementModelCommandHandler(None).handle(ActivateEngagementModelCommand(model_id))


class TestActivateEngagementModelCommandHandler:
    async def test_chosen_version_replaces_the_active_one(self, monkeypatch):
        registry = FakeRegistry(monkeypatch)
        old, new = model_row(is_active=True), model_row()
        registry.rows += [old, new]

        view = await activate(new.id)

        assert (view.id, view.is_active, old.is_active) == (new.id, True, False)

    async def test_unknown_version_is_not_found(self, monkeypatch):
        FakeRegistry(monkeypatch)

        with pytest.raises(ExecutionError) as error:
            await activate(uuid4())
        assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_NOT_FOUND

    async def test_reactivating_already_active_version_keeps_it_active(self, monkeypatch):
        registry = FakeRegistry(monkeypatch)
        active = model_row(is_active=True)
        registry.rows.append(active)

        view = await activate(active.id)

        assert (view.id, view.is_active) == (active.id, True)
