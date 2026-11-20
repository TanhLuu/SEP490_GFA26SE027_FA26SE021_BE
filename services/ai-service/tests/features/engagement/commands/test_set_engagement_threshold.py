from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement import handlers
from app.features.engagement.commands import SetEngagementThresholdCommand
from app.features.engagement.model_administration import ThresholdBody
from tests.common.engagement import FakeRegistry, model_row


def set_threshold(model_id, threshold):
    return handlers.SetEngagementThresholdCommandHandler(None).handle(SetEngagementThresholdCommand(model_id, ThresholdBody(threshold=threshold)))


class TestSetEngagementThresholdCommandHandler:
    async def test_manual_threshold_is_saved(self, monkeypatch):
        registry = FakeRegistry(monkeypatch)
        row = model_row(threshold=0.4)
        registry.rows.append(row)

        view = await set_threshold(row.id, 0.3)

        assert (view.threshold, view.trained_threshold, view.threshold_source) == (0.3, 0.4, "MANUAL")

    async def test_empty_threshold_restores_the_trained_one(self, monkeypatch):
        registry = FakeRegistry(monkeypatch)
        row = model_row(threshold=0.3, trained_threshold=0.4, threshold_source="MANUAL")
        registry.rows.append(row)

        view = await set_threshold(row.id, None)

        assert (view.threshold, view.threshold_source) == (0.4, "TRAINED")

    async def test_unknown_version_is_not_found(self, monkeypatch):
        FakeRegistry(monkeypatch)

        with pytest.raises(ExecutionError) as error:
            await set_threshold(uuid4(), 0.4)
        assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_NOT_FOUND

    @pytest.mark.parametrize("threshold", [0.04, 0.96])
    def test_threshold_outside_five_to_ninety_five_percent_is_rejected(self, threshold):
        with pytest.raises(ValidationError):
            ThresholdBody(threshold=threshold)
