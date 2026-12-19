from datetime import datetime, timezone
from types import SimpleNamespace
from uuid import uuid4

import pytest
from pydantic import ValidationError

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


def classify(*members, threshold=None, association=None):
    return handlers.ClassifyCommandHandler(None).handle(ClassifyCommand(ClassifyBody(
        tenant_id=uuid4(), members=members, threshold=threshold, association=association)))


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

    async def test_forest_scores_before_rounding(self, monkeypatch, trained):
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
        # A single leaf moves nothing: no feature explains the forest's answer.
        assert below.reasons == []

        at_threshold = (await classify(signals, threshold=0.49996)).members[0]
        assert (at_threshold.classification, at_threshold.probability) == ("NEEDS_ATTENTION", 0.5)
        assert at_threshold.reasons == []

    async def test_reasons_come_from_the_forest_that_decided(self, monkeypatch, trained):
        row = active_model(monkeypatch, trained)
        row.threshold, row.selected_algorithm = 0.5, "random_forest"
        # Root splits on events (log1p(count) <= 1): few events -> 0.8, more -> 0.2. The regression disagrees on purpose.
        row.random_forest = {"kind": "random_forest", "model": {"trees": [{
            "left": [1, -1, -1], "right": [2, -1, -1], "feature": [0, -2, -2], "threshold": [1.0, -2, -2],
            "probability": [0.5, 0.8, 0.2]}]}}
        row.logistic_regression = {"kind": "logistic_regression", "model": {
            "intercept": 0, "coefficients": [0, 0, 0, 5, 0, 0], "mean": [0] * 6, "scale": [1] * 6}}

        few = (await classify(member(events_attended=0, b2b_connections_made=0))).members[0]
        many = (await classify(member(events_attended=3))).members[0]

        assert (few.classification, few.probability) == ("NEEDS_ATTENTION", 0.8)
        assert [(r.feature, r.effect, r.weight) for r in few.reasons] == [("events_attended", "RAISES", 0.3)]
        assert (many.classification, many.probability) == ("NORMAL", 0.2)
        assert [(r.feature, r.effect, r.weight) for r in many.reasons] == [("events_attended", "LOWERS", -0.3)]

    async def test_trained_model_is_calibrated_and_explains_shares_as_their_activity(self, monkeypatch, trained):
        row = active_model(monkeypatch, trained)
        quiet = member(events_attended=0, events_offered=2, community_participations=0, community_offered=1,
                       previous_total=0, days_to_term_end=20)

        result = await classify(quiet)

        assert result.model.calibrated is True
        assert {"brier", "ece"} <= set(result.model.test_metrics)
        assert all(r.feature in {"events_attended", "community_participations", "b2b_posts_published",
                                 "b2b_connections_made", "activity_change", "months_to_term_end", "activity_vs_association",
                                 "b2b_vs_association"}
                   for r in result.members[0].reasons)
        assert row.random_forest["feature_version"] == "member-renewal-v2"

    @pytest.mark.parametrize(("days", "coefficient", "shown"), [
        (20, -1.0, "RAISES"),   # ending soon raises the risk: shown
        (300, -1.0, "LOWERS"),  # far off lowers it: shown
        (300, 1.0, None),       # far off said to raise the risk: not a reason a reader can follow
        (20, 1.0, None),        # ending soon said to lower it: neither
        (None, -1.0, None),     # no end date: never a reason
    ])
    async def test_the_term_end_is_a_reason_only_in_the_expected_direction(self, monkeypatch, trained, days, coefficient, shown):
        row = active_model(monkeypatch, trained)
        row.selected_algorithm, row.threshold = "logistic_regression", 0.5
        # Only months to term end (centred at 6 months) moves the score; a negative coefficient: the nearer, the riskier.
        row.logistic_regression = {"kind": "logistic_regression", "model": {
            "intercept": 0.0, "coefficients": [0, 0, 0, 0, 0, coefficient], "mean": [0, 0, 0, 0, 0, 6], "scale": [1] * 6}}

        result = (await classify(member(events_attended=1, events_offered=2, days_to_term_end=days))).members[0]

        assert [r.effect for r in result.reasons if r.feature == "months_to_term_end"] == ([shown] if shown else [])

    # Average member: 0/1 events, 2/3 surveys, no B2B activity, 2 activities in all.
    AVERAGE = {"members": 40, "events_attended": 0, "events_offered": 1, "community_participations": 2,
               "community_offered": 3, "b2b_activity": 0, "total_activity": 2}

    @pytest.mark.parametrize(("feature", "signals", "direction"), [
        (0, {}, None),                                  # 0/1 events like everyone else: not a reason
        (0, {"events_attended": 1}, "LOWERS"),
        (1, {}, "RAISES"),
        (1, {"community_participations": 3}, "LOWERS"),
        (2, {}, None),                                  # nobody trades: not a reason
        (2, {"b2b_posts_published": 1}, "LOWERS"),
        (3, {}, "RAISES"),
        (3, {"community_participations": 2}, None),     # exactly the average
        (3, {"community_participations": 3}, "LOWERS"),
        (4, {}, "RAISES"),                              # nothing in either month
        (4, {"previous_total": 2, "community_participations": 1}, "RAISES"),
        (4, {"community_participations": 1}, "LOWERS"),  # 0 -> 1 is not a decline
        (4, {"previous_total": 1, "community_participations": 1}, "LOWERS"),
    ])
    @pytest.mark.parametrize("effect", ["RAISES", "LOWERS"])
    async def test_a_reason_reads_the_way_it_moves_the_risk(self, monkeypatch, trained, feature, signals, direction, effect):
        row = active_model(monkeypatch, trained)
        row.selected_algorithm, row.threshold = "logistic_regression", 0.5
        # One feature alone pushes the score, up or down whatever the member did.
        push = 1.0 if effect == "RAISES" else -1.0
        row.logistic_regression = {"kind": "logistic_regression", "feature_version": "member-renewal-v2", "model": {
            "intercept": 0.0, "coefficients": [push if i == feature else 0 for i in range(6)],
            "mean": [-50.0] * 6, "scale": [1] * 6}}

        result = (await classify(member(**{"events_offered": 1, "community_offered": 3} | signals), association=self.AVERAGE)).members[0]

        assert [r.effect for r in result.reasons] == ([effect] if effect == direction else [])

    async def test_a_model_trained_on_v1_features_is_still_served(self, monkeypatch, trained):
        row = active_model(monkeypatch, trained)
        row.selected_algorithm = "logistic_regression"
        row.logistic_regression = {"kind": "logistic_regression", "model": {
            "intercept": 0.0, "coefficients": [0.0] * 6, "mean": [0.0] * 6, "scale": [1.0] * 6}}

        result = await classify(member(events_offered=3))

        assert (result.members[0].probability, result.model.calibrated) == (0.5, False)

    async def test_without_active_model_nothing_is_classified(self, monkeypatch):
        async def none(_):
            return None
        monkeypatch.setattr(renewal_registry, "active", none)

        with pytest.raises(ExecutionError) as error:
            await classify(member())
        assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_UNAVAILABLE

    async def test_the_same_member_is_judged_against_its_own_association(self, monkeypatch, trained):
        active_model(monkeypatch, trained)
        quiet_member = member(events_attended=0, events_offered=2, community_participations=0, community_offered=2,
                              previous_total=0, days_to_term_end=60)
        quiet = {"members": 40, "events_attended": 0.1, "events_offered": 2, "community_participations": 0.1,
                 "community_offered": 2, "b2b_activity": 0.0, "total_activity": 0.2}
        busy = {"members": 40, "events_attended": 5, "events_offered": 8, "community_participations": 4,
                "community_offered": 5, "b2b_activity": 3, "total_activity": 12}

        among_quiet = (await classify(quiet_member, association=quiet)).members[0]
        among_busy = (await classify(quiet_member, association=busy)).members[0]

        assert among_busy.probability > among_quiet.probability
        assert any(r.feature == "activity_vs_association" and r.effect == "RAISES" for r in among_busy.reasons)

    @pytest.mark.parametrize("bad", [{"members": 0}, {"total_activity": -1}, {"events_offered": float("inf")}])
    def test_malformed_association_averages_are_rejected(self, bad):
        values = {"members": 3, "events_attended": 1, "events_offered": 2, "community_participations": 1,
                  "community_offered": 1, "b2b_activity": 0, "total_activity": 2} | bad
        with pytest.raises(ValidationError):
            ClassifyBody(tenant_id=uuid4(), members=(member(),), association=values)

    async def test_without_association_averages_no_comparison_is_given_as_a_reason(self, monkeypatch, trained):
        active_model(monkeypatch, trained)

        result = (await classify(member(events_attended=0, events_offered=4, previous_total=9, days_to_term_end=20))).members[0]

        assert {r.feature for r in result.reasons} <= {"activity_change", "months_to_term_end"}
