from uuid import uuid4

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement import handlers
from app.features.engagement.commands import DeleteEngagementModelCommand
from tests.common.engagement import FakeRegistry, model_row


def delete(model_id):
    return handlers.DeleteEngagementModelCommandHandler(None).handle(DeleteEngagementModelCommand(model_id))


class TestDeleteEngagementModelCommandHandler:
    async def test_unused_version_is_deleted(self, monkeypatch):
        registry = FakeRegistry(monkeypatch)
        row = model_row()
        registry.rows.append(row)

        assert await delete(row.id) == {"deleted": True}
        assert registry.rows == []

    async def test_active_version_is_kept(self, monkeypatch):
        registry = FakeRegistry(monkeypatch)
        row = model_row(is_active=True)
        registry.rows.append(row)

        with pytest.raises(ExecutionError) as error:
            await delete(row.id)

        assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_IN_USE
        assert registry.rows == [row]

    async def test_unknown_version_is_not_found(self, monkeypatch):
        FakeRegistry(monkeypatch)

        with pytest.raises(ExecutionError) as error:
            await delete(uuid4())
        assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_NOT_FOUND
