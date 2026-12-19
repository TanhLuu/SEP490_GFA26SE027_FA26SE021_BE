"""Calibrated, explainable JSON inference of the member classifiers."""
import pytest

from app.features.engagement.renewal_features import (FEATURE_VERSION, AssociationContext, MemberObservation,
                                                       association_context, share, vector)
from app.features.engagement.renewal_model import (calibrate, forest_contributions, probability, raw_probability,
                                                   validate_artifact)
from app.features.engagement.renewal_training import expected_calibration_error, train
from app.features.engagement.synthetic_cohort import generate


@pytest.fixture(scope="module")
def trained():
    return train(generate(300, seed=11), synthetic=True, seed=11)


def observation(**values):
    base = dict(events_attended=1, community_participations=0, b2b_posts_published=0, b2b_connections_made=None,
                previous_total=2, days_to_term_end=40, events_offered=3, community_offered=2)
    return MemberObservation(**{**base, **values})


def test_share_compares_the_member_with_what_its_association_offered():
    assert share(0, 2) == 0.25 and share(0, 20) == pytest.approx(1 / 22)
    assert share(None, 4) == share(3, None) == share(0, 0) == 0.5
    assert share(9, 3) == 0.8  # never more than everything offered


PEERS = AssociationContext(members=12, events_attended=1.5, events_offered=3, community_participations=1.0,
                           community_offered=2, b2b_activity=0.5, total_activity=3.0)


def test_member_is_compared_with_its_association_not_a_fixed_standard():
    quiet = AssociationContext(members=30, events_attended=0.1, events_offered=2, community_participations=0.2,
                               community_offered=2, b2b_activity=0.0, total_activity=0.3)
    busy = AssociationContext(members=30, events_attended=6, events_offered=8, community_participations=4,
                              community_offered=5, b2b_activity=3, total_activity=13)
    member = observation(events_attended=0, events_offered=2, community_participations=0, community_offered=2,
                         b2b_posts_published=0, b2b_connections_made=0, previous_total=0)

    in_quiet, in_busy = vector(member, association=quiet), vector(member, association=busy)

    assert all(abs(value) < 0.3 for value in in_quiet[:4])   # about average among quiet peers
    assert all(value < -0.4 for value in in_busy[:4])        # far below busy peers
    assert vector(member) == (0.0, 0.0, 0.0, 0.0, in_quiet[4], in_quiet[5])  # no averages: neutral comparison


def test_association_average_counts_only_members_the_model_scores():
    members = [observation(events_attended=2, events_offered=4), observation(events_attended=0, events_offered=4),
               observation(events_attended=None, community_participations=None, b2b_posts_published=None)]
    context = association_context(members)

    assert (context.members, context.events_attended, context.events_offered) == (2, 1.0, 4.0)
    assert association_context([]) is None


def test_forest_contributions_add_up_to_the_forest_probability(trained):
    forest = trained.artifacts["random_forest"]
    x = vector(observation(), association=PEERS)
    roots = sum(tree["probability"][0] for tree in forest["model"]["trees"]) / len(forest["model"]["trees"])

    assert sum(forest_contributions(forest, x)) == pytest.approx(raw_probability(forest, x) - roots, abs=1e-9)


def test_calibration_keeps_the_ranking_and_lowers_balanced_estimates(trained):
    for name in ("logistic_regression", "random_forest"):
        artifact = trained.artifacts[name]
        assert artifact["feature_version"] == FEATURE_VERSION and artifact["calibration"]["method"] == "sigmoid"
        raw = [i / 20 for i in range(1, 20)]
        served = [calibrate(artifact, p) for p in raw]
        assert served == sorted(served) and len(set(served)) == len(served)


def test_calibrated_probability_matches_the_observed_share_on_unseen_companies(trained):
    metrics = trained.metrics[trained.selected_algorithm]["test"]
    rows = [(vector(row.observation, association=row.association), row.non_renewal) for row in generate(300, seed=99)]
    rows = [(x, y) for x, y in rows if x is not None]
    selected = trained.artifacts[trained.selected_algorithm]
    served = [probability(selected, x) for x, _ in rows]
    labels = [y for _, y in rows]

    assert "ece" in metrics and metrics["ece"] < 0.1
    assert abs(sum(served) / len(served) - sum(labels) / len(labels)) < 0.06
    # The same model without its calibration overstates the share of members who leave.
    uncalibrated = [raw_probability(selected, x) for x, _ in rows]
    assert expected_calibration_error(labels, served) < expected_calibration_error(labels, uncalibrated)


@pytest.mark.parametrize("calibration", [{"method": "sigmoid", "a": 0, "b": 0}, {"method": "isotonic", "a": 1, "b": 0},
                                         {"method": "sigmoid", "a": 1}, {"method": "sigmoid", "a": 1, "b": float("nan")}])
def test_malformed_calibration_is_rejected(trained, calibration):
    artifact = dict(trained.artifacts["logistic_regression"], calibration=calibration)
    with pytest.raises(ValueError):
        validate_artifact(artifact)


def test_feature_versions_describe_different_inputs():
    member = observation()
    # Same length, different meaning: classification always builds the vector of the model's own version.
    assert len(vector(member, "member-renewal-v1")) == len(vector(member, association=PEERS))
    assert vector(member, "member-renewal-v1") != vector(member, association=PEERS)
    with pytest.raises(ValueError):
        vector(member, "member-renewal-v9")
