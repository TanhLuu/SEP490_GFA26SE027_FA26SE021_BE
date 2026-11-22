from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement import handlers
from app.features.engagement.commands import TrainEngagementModelCommand
from app.features.engagement.model_administration import TrainBody
from tests.common.engagement import FakeRegistry

SMALL = {"companies": 60, "observations_per_company": 2, "rf_trees": 10}


def train(body):
    return handlers.TrainEngagementModelCommandHandler(None).handle(TrainEngagementModelCommand(body))


class TestTrainEngagementModelCommandHandler:
    async def test_synthetic_training_stores_a_new_version(self, monkeypatch):
        registry = FakeRegistry(monkeypatch)
        actor = uuid4()

        view = await train(TrainBody(source="SYNTHETIC", actor_account_id=actor, activate=True, parameters=SMALL))

        assert (view.source, view.synthetic, view.is_active, view.created_by_account_id) == ("SYNTHETIC", True, True, actor)
        assert view.selected_algorithm in ("logistic_regression", "random_forest")
        assert len(registry.rows) == 1

    async def test_too_little_observed_data_stores_nothing(self, monkeypatch):
        registry = FakeRegistry(monkeypatch)

        with pytest.raises(ExecutionError) as error:
            await train(TrainBody(source="OBSERVED", actor_account_id=uuid4(), csv="company_key,non_renewal\na,1"))

        assert error.value.code == ErrorCode.ENGAGEMENT_INVALID_INPUT
        assert registry.rows == []

    @pytest.mark.parametrize("extra", [{"csv": "x"}, {"parameters": {"companies": 49}}])
    def test_synthetic_request_out_of_contract_is_rejected(self, extra):
        with pytest.raises(ValidationError):
            TrainBody(source="SYNTHETIC", actor_account_id=uuid4(), **extra)
