from math import log1p
from uuid import uuid4

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement import handlers, trained_model
from app.features.engagement.classification_schemas import ClassifyBody, MemberSignals
from app.features.engagement.commands import ClassifyCommand


@pytest.fixture(scope="module")
def trained():
    return trained_model.current()


def use_model(monkeypatch, model, **changes):
    model = model.model_copy(update=changes)
    monkeypatch.setattr(trained_model, "current", lambda: model)
    return model


def member(**values):
    base = dict(subject_id=uuid4(), events_attended=0, community_participations=0, b2b_posts_published=0,
                b2b_connections_made=0, previous_total=0, days_to_term_end=200)
    return MemberSignals(**{**base, **values})


def classify(*members):
    return handlers.ClassifyCommandHandler().handle(ClassifyCommand(ClassifyBody(tenant_id=uuid4(), members=members)))


class TestClassifyCommandHandler:
    """Check non-renewal decisions, the evidence behind them and batch isolation."""

    async def test_A_incoming_connections_alone_are_insufficient(self, monkeypatch, trained):
        use_model(monkeypatch, trained)
        item = member(events_attended=None, community_participations=None, b2b_posts_published=None, b2b_connections_made=5)
        result = (await classify(item)).members[0]
        assert (result.classification, result.probability, result.reasons) == ("INSUFFICIENT_DATA", None, [])

    async def test_N_more_attendance_does_not_raise_nonrenewal_risk(self, monkeypatch, trained):
        use_model(monkeypatch, trained)
        cohort = [member(events_attended=n, event_opportunities=20, previous_total=20,
                         days_to_term_end=1, b2b_posts_published=2, b2b_connections_made=2)
                  for n in range(21)]

        result = await classify(*cohort)

        scores = [item.probability for item in result.members]
        assert all(score is not None for score in scores)
        assert scores == sorted(scores, reverse=True)

    async def test_A_unknown_expiry_is_never_a_reason(self, monkeypatch, trained):
        use_model(monkeypatch, trained, model_artifact={"model": {
            "intercept": 0, "coefficients": [0, 0, 0, 0, 0, 1], "mean": [0] * 6, "scale": [1] * 6,
        }})
        assert not (await classify(member(days_to_term_end=None))).members[0].reasons
        assert (await classify(member(days_to_term_end=360))).members[0].reasons[0].feature == "months_to_term_end"

    async def test_N_the_models_own_threshold_decides(self, monkeypatch, trained):
        signals = member(previous_total=8, days_to_term_end=10)
        for threshold, expected in ((0.05, "NEEDS_ATTENTION"), (0.95, "NORMAL")):
            use_model(monkeypatch, trained, threshold=threshold)

            result = await classify(signals)

            assert (result.members[0].classification, result.model.threshold) == (expected, threshold)

    async def test_B_scores_before_rounding(self, monkeypatch, trained):
        artifact = {"model": {"intercept": -0.00016, "coefficients": [0] * 6, "mean": [0] * 6, "scale": [1] * 6}}
        use_model(monkeypatch, trained, threshold=0.5, model_artifact=artifact)
        signals = member(events_attended=3, community_participations=None)

        below = (await classify(signals)).members[0]
        assert (below.classification, below.probability) == ("NORMAL", 0.5)
        assert below.reasons == []

        # An intercept of zero gives exactly 0.5, without floating-point ambiguity.
        artifact["model"]["intercept"] = 0
        at_threshold = (await classify(signals)).members[0]
        assert (at_threshold.classification, at_threshold.probability) == ("NEEDS_ATTENTION", 0.5)
        assert at_threshold.reasons == []

    async def test_B_invalid_member_does_not_break_valid_peers(self, monkeypatch, trained):
        use_model(monkeypatch, trained)
        members = [member() for _ in range(500)]
        members[70] = member(events_attended=3, event_opportunities=2)
        result = await classify(*members)
        assert [m.subject_id for m in result.members] == [m.subject_id for m in members]
        assert result.model.model_version == trained.model_version
        assert result.members[70].classification == "INSUFFICIENT_DATA"
        assert sum(m.probability is not None for m in result.members) == 499

    async def test_N_explanations_follow_regression_coefficients(self, monkeypatch, trained):
        use_model(monkeypatch, trained, threshold=0.5, model_artifact={"model": {
            "intercept": 0, "coefficients": [0, 0.2, 0, 0, 0, 0],
            "mean": [0] * 6, "scale": [1] * 6,
        }})
        result = await classify(member(community_participations=2))
        assert [(r.feature, r.effect, r.weight) for r in result.members[0].reasons] == [
            ("community_participations", "RAISES", round(0.2 * log1p(2), 4))]

    async def test_A_without_a_usable_model_nothing_is_classified(self, monkeypatch):
        def damaged():
            raise ValueError("Unsupported model artifact.")
        monkeypatch.setattr(trained_model, "current", damaged)

        with pytest.raises(ExecutionError) as error:
            await classify(member())
        assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_UNAVAILABLE
