from math import log1p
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
    row = SimpleNamespace(model_version=result.model_version, threshold=result.threshold,
        model_artifact=result.model_artifact, metrics=result.metrics, synthetic=True,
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


def test_duplicate_subjects_are_rejected_before_classification():
    item = member()
    with pytest.raises(ValueError, match="Repeated subject"):
        ClassifyBody(tenant_id=uuid4(), members=[item, item])


@pytest.mark.parametrize("field", ["events_attended", "previous_total", "older_total", "days_to_term_end"])
def test_boolean_is_not_an_activity_count(field):
    with pytest.raises(ValueError):
        member(**{field: True})


class TestClassifyCommandHandler:
    async def test_incoming_connections_alone_are_insufficient(self, monkeypatch, trained):
        active_model(monkeypatch, trained)
        item = member(events_attended=None, community_participations=None, b2b_posts_published=None, b2b_connections_made=5)
        result = (await classify(item)).members[0]
        assert (result.classification, result.probability, result.reasons) == ("INSUFFICIENT_DATA", None, [])

    def test_trained_model_never_increases_risk_with_more_attendance(self, trained):
        from app.features.engagement.renewal_model import probability
        from app.features.engagement.renewal_features import MemberObservation, vector
        artifact = trained.model_artifact
        scores = [probability(artifact, vector(MemberObservation(n, 0, 2, 2, 20, 1, 20, 5, 20))) for n in range(21)]
        assert scores == sorted(scores, reverse=True)

    async def test_unknown_expiry_is_never_a_reason(self, monkeypatch, trained):
        row = active_model(monkeypatch, trained)
        row.model_artifact = { "model": {
            "intercept": 0, "coefficients": [0, 0, 0, 0, 0, 1], "mean": [0] * 6, "scale": [1] * 6,
        }}
        assert not (await classify(member(days_to_term_end=None))).members[0].reasons
        assert (await classify(member(days_to_term_end=360))).members[0].reasons[0].feature == "months_to_term_end"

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

    async def test_scores_before_rounding(self, monkeypatch, trained):
        row = active_model(monkeypatch, trained)
        row.threshold = 0.5
        row.model_artifact = {"model": {
            "intercept": -0.00016, "coefficients": [0] * 6, "mean": [0] * 6, "scale": [1] * 6,
        }}
        signals = member(events_attended=3, community_participations=None)

        below = (await classify(signals)).members[0]
        assert (below.classification, below.probability) == ("NORMAL", 0.5)
        assert below.reasons == []

        at_threshold = (await classify(signals, threshold=0.49996)).members[0]
        assert (at_threshold.classification, at_threshold.probability) == ("NEEDS_ATTENTION", 0.5)
        assert at_threshold.reasons == []

    async def test_invalid_member_does_not_break_valid_peers(self, monkeypatch, trained):
        active_model(monkeypatch, trained)
        members = [member() for _ in range(200)]
        members[70] = member(events_attended=3, event_opportunities=2)
        result = await classify(*members)
        assert [m.subject_id for m in result.members] == [m.subject_id for m in members]
        assert result.members[70].classification == "INSUFFICIENT_DATA"
        assert sum(m.probability is not None for m in result.members) == 199

    async def test_explanations_follow_regression_coefficients(self, monkeypatch, trained):
        row = active_model(monkeypatch, trained)
        row.model_artifact = {"model": {
            "intercept": 0, "coefficients": [0, 0.2, 0, 0, 0, 0],
            "mean": [0] * 6, "scale": [1] * 6,
        }}
        result = await classify(member(community_participations=2), threshold=0.5)
        assert [(r.feature, r.effect, r.weight) for r in result.members[0].reasons] == [
            ("community_participations", "RAISES", round(0.2 * log1p(2), 4))]

    async def test_without_active_model_nothing_is_classified(self, monkeypatch):
        async def none(_):
            return None
        monkeypatch.setattr(renewal_registry, "active", none)

        with pytest.raises(ExecutionError) as error:
            await classify(member())
        assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_UNAVAILABLE
