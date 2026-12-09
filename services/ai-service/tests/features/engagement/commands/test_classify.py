from datetime import datetime, timezone
from types import SimpleNamespace
from uuid import uuid4

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement import handlers, renewal_registry
from app.features.engagement.classification_schemas import ClassifyBody, MemberSignals
from app.features.engagement.commands import ClassifyCommand
from app.features.engagement.renewal_training import train
from app.features.engagement.synthetic_cohort import generate


@pytest.fixture(scope="module")
def trained():
    return train(generate(300, seed=7), synthetic=True, seed=7)


def active_model(monkeypatch, result):
    row = SimpleNamespace(model_version=result.model_version, selected_algorithm=result.selected_algorithm,
        threshold=result.threshold, logistic_regression=result.artifacts["logistic_regression"],
        random_forest=result.artifacts["random_forest"], metrics=result.metrics, synthetic=True,
        trained_at=datetime(2026, 11, 8, tzinfo=timezone.utc), training_rows=result.training_rows)

    async def active(_):
        return row
    monkeypatch.setattr(renewal_registry, "active", active)
    return row


def member(**values):
    base = dict(subject_id=uuid4(), events_attended=0, community_participations=0, b2b_posts_published=0,
                b2b_connections_made=0, previous_total=0, days_to_term_end=200)
    return MemberSignals(**{**base, **values})


def classify(*members, threshold=None):
    return handlers.ClassifyCommandHandler(None).handle(ClassifyCommand(ClassifyBody(tenant_id=uuid4(), members=members, threshold=threshold)))


class TestClassifyCommandHandler:
    async def test_every_member_gets_a_classification(self, monkeypatch, trained):
        active_model(monkeypatch, trained)
        members = (member(events_attended=6, community_participations=4, previous_total=12), member(previous_total=8, days_to_term_end=10))

        result = await classify(*members)

        assert [m.subject_id for m in result.members] == [m.subject_id for m in members]
        assert result.model.model_version == trained.model_version

    async def test_association_threshold_is_applied(self, monkeypatch, trained):
        active_model(monkeypatch, trained).threshold = 0.95

        result = await classify(member(previous_total=8, days_to_term_end=10), threshold=0.05)

        assert (result.members[0].classification, result.model.applied_threshold) == ("NEEDS_ATTENTION", 0.05)

    async def test_forest_scores_before_rounding_and_reasons_come_from_regression(self, monkeypatch, trained):
        row = active_model(monkeypatch, trained)
        row.threshold = 0.5
        row.selected_algorithm = "random_forest"
        row.random_forest = {"kind": "random_forest", "model": {"trees": [{"left": [-1], "probability": [0.49996]}]}}
        row.logistic_regression = {"kind": "logistic_regression", "model": {
            "intercept": 5, "coefficients": [-1, -2, 0, 0, 0, 0],
            "mean": [0, 4, 0, 0, 0, 0], "scale": [1] * 6,
        }}
        signals = member(events_attended=3, community_participations=None)

        below = (await classify(signals)).members[0]
        assert (below.classification, below.probability) == ("NORMAL", 0.5)
        assert [(reason.feature, reason.effect) for reason in below.reasons] == [("events_attended", "LOWERS")]

        at_threshold = (await classify(signals, threshold=0.49996)).members[0]
        assert (at_threshold.classification, at_threshold.probability) == ("NEEDS_ATTENTION", 0.5)
        assert at_threshold.reasons == []

    async def test_without_active_model_nothing_is_classified(self, monkeypatch):
        async def none(_):
            return None
        monkeypatch.setattr(renewal_registry, "active", none)

        with pytest.raises(ExecutionError) as error:
            await classify(member())
        assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_UNAVAILABLE
