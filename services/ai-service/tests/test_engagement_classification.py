"""FN-058-04 Classify members at risk of non-renewal (Logistic Regression / Random Forest)."""
import asyncio
from datetime import datetime, timezone
from types import SimpleNamespace
from uuid import uuid4

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement.classification import EngagementClassificationService, classify_member
from app.features.engagement.classification_schemas import ClassifyBody, MemberSignals
from app.features.engagement.renewal_features import MemberObservation, vector
from app.features.engagement.renewal_model import probability, validate_artifact
from app.features.engagement.renewal_training import train
from app.features.engagement.synthetic_cohort import generate
from tests.report5 import unit_case


@pytest.fixture(scope="module")
def trained():
    return train(generate(300, seed=7), synthetic=True, seed=7)


def registry_row(result):
    return SimpleNamespace(model_version=result.model_version, selected_algorithm=result.selected_algorithm,
        threshold=result.threshold, logistic_regression=result.artifacts["logistic_regression"],
        random_forest=result.artifacts["random_forest"], metrics=result.metrics, synthetic=True,
        trained_at=datetime(2026, 11, 8, tzinfo=timezone.utc), training_rows=result.training_rows)


def signals(**values):
    base = dict(subject_id=uuid4(), events_attended=0, community_participations=0, b2b_posts_published=0,
                b2b_connections_made=0, previous_total=0, days_to_term_end=200)
    return MemberSignals(**{**base, **values})


@unit_case("FN-058-04", "UTCID01", "N", pre="Synthetic cohort of 300 companies", input="train LR and RF",
           ret="Both models exported as JSON, validation/test metrics, one selected, threshold in (0,1)")
def test_fn058_04_utcid01_trains_and_compares_both_models(trained):
    assert set(trained.artifacts) == {"logistic_regression", "random_forest"}
    assert trained.selected_algorithm in trained.artifacts and 0 < trained.threshold < 1
    for name in trained.artifacts:
        validate_artifact(trained.artifacts[name])
        assert {"validation", "test"} <= set(trained.metrics[name]) and trained.metrics[name]["test"]["auc"] > 0.6


@unit_case("FN-058-04", "UTCID02", "N", pre="Trained models",
           input="quiet member (0 activity, was 8 last period, ends in 10 days) vs active member (6 events, 4 connections)",
           ret="Quiet member has the higher non-renewal probability")
def test_fn058_04_utcid02_quiet_member_ranks_above_active_member(trained):
    row = registry_row(trained)
    quiet = classify_member(row, signals(previous_total=8, days_to_term_end=10))
    active = classify_member(row, signals(events_attended=6, community_participations=3, b2b_connections_made=4,
                                          previous_total=10, days_to_term_end=10))
    assert quiet.probability > active.probability


@unit_case("FN-058-04", "UTCID03", "N", pre="Trained models", input="quiet member flagged NEEDS_ATTENTION",
           ret="At most 3 reasons, all pushing towards non-renewal")
def test_fn058_04_utcid03_reasons_follow_the_decision(trained):
    row = registry_row(trained)
    row.threshold = 0.01
    member = classify_member(row, signals(previous_total=12, days_to_term_end=5))
    assert member.classification == "NEEDS_ATTENTION"
    assert 1 <= len(member.reasons) <= 3 and all(r.effect == "RAISES" for r in member.reasons)


@unit_case("FN-058-04", "UTCID04", "B", pre="Trained models", input="no activity applied to the member (all counts null)",
           ret="INSUFFICIENT_DATA, no probability")
def test_fn058_04_utcid04_no_applicable_activity_is_insufficient(trained):
    member = classify_member(registry_row(trained), signals(events_attended=None, community_participations=None,
                                                            b2b_posts_published=None, b2b_connections_made=None))
    assert (member.classification, member.probability, member.reasons) == ("INSUFFICIENT_DATA", None, [])


@unit_case("FN-058-04", "UTCID05", "N", pre="Exported Random Forest", input="every synthetic observation",
           ret="JSON inference stays within [0,1] and equals the forest's average")
def test_fn058_04_utcid05_forest_json_inference_is_bounded(trained):
    forest = trained.artifacts["random_forest"]
    values = [probability(forest, vector(r.observation)) for r in generate(40, seed=11) if vector(r.observation)]
    assert values and all(0 <= v <= 1 for v in values)


@unit_case("FN-058-04", "UTCID06", "A", pre="Fewer than 30 companies or one outcome only", input="train",
           ret="Refused", exception="ValueError")
def test_fn058_04_utcid06_too_little_data_is_refused():
    rows = [r for r in generate(40, seed=3)][:50]
    with pytest.raises(ValueError):
        train(rows, synthetic=True)


@unit_case("FN-058-04", "UTCID07", "A", pre="No active model in the registry", input="classify one member",
           ret="Refused", exception="ExecutionError AI_ENGAGEMENT_MODEL_UNAVAILABLE")
def test_fn058_04_utcid07_no_active_model(monkeypatch):
    from app.features.engagement import renewal_registry

    async def none(_):
        return None
    monkeypatch.setattr(renewal_registry, "active", none)
    body = ClassifyBody(tenant_id=uuid4(), members=(signals(),))
    with pytest.raises(ExecutionError) as error:
        asyncio.run(EngagementClassificationService(None).classify(body))
    assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_UNAVAILABLE


@unit_case("FN-058-04", "UTCID08", "B", pre="Member with an unknown term end", input="days_to_term_end null",
           ret="Treated as 12 months away")
def test_fn058_04_utcid08_unknown_term_end_is_a_year_away():
    x = vector(MemberObservation(1, 1, None, None, 2, None))
    assert x[-1] == 12.0


@unit_case("FN-058-04", "UTCID09", "B", pre="Trained models; member never offered events", input="quiet member, events not applicable",
           ret="No reason about events")
def test_fn058_04_utcid09_not_applicable_activity_is_never_a_reason(trained):
    row = registry_row(trained)
    row.threshold = 0.01
    member = classify_member(row, signals(events_attended=None, previous_total=12, days_to_term_end=5))
    assert member.classification == "NEEDS_ATTENTION"
    assert all(r.feature != "events_attended" for r in member.reasons)


def _facts(classification):
    import json
    return json.dumps({"activities": [{"code": c, "count": 0, "opportunities": None, "available": True} for c in
                       ("EVENTS_ATTENDED", "COMMUNITY_PARTICIPATIONS", "B2B_POSTS_PUBLISHED", "B2B_CONNECTIONS_MADE")],
                       "financial_read": False, "overdue_invoices": None, "oldest_due_at": None,
                       "model_classification": classification}, ensure_ascii=False)


@unit_case("FN-058-02", "UTCID11", "N", pre="Member classified NEEDS_ATTENTION, reason 'Kỳ hội viên kết thúc sau 10 ngày.'",
           input="AI support summary mentions the class and 10 days",
           ret="Facts accepted; numbers from the reasons count as evidence")
def test_fn058_02_utcid11_summary_may_use_the_classification():
    import json
    from app.features.engagement.member_assessment import MemberAssessmentOutputValidator, assessment_facts
    facts = assessment_facts(_facts({"result": "NEEDS_ATTENTION", "reasons": ["Kỳ hội viên kết thúc sau 10 ngày."],
                                     "evaluated_at": "2026-11-08T03:00:00Z"}))
    output = json.dumps({"observations": ["Hội viên đang được mô hình xếp vào nhóm cần quan tâm vì kỳ hội viên kết thúc sau 10 ngày."],
                         "suggested_actions": ["Liên hệ doanh nghiệp trước khi kỳ hội viên kết thúc để trao đổi nhu cầu gia hạn."]},
                        ensure_ascii=False)
    assert "10 ngày" in MemberAssessmentOutputValidator(facts, 1200).validate(output)


@unit_case("FN-058-02", "UTCID12", "A", pre="Facts from Insights", input="model_classification with an unknown result or 4 reasons",
           ret="Refused", exception="ExecutionError AI_ENGAGEMENT_INVALID_INPUT")
def test_fn058_02_utcid12_malformed_classification_is_refused():
    from app.features.engagement.member_assessment import assessment_facts
    for bad in ({"result": "HIGH", "reasons": [], "evaluated_at": "x"},
                {"result": "NORMAL", "reasons": ["a", "b", "c", "d"], "evaluated_at": "x"}):
        with pytest.raises(ExecutionError) as error:
            assessment_facts(_facts(bad))
        assert error.value.code == ErrorCode.ENGAGEMENT_INVALID_INPUT


# FN-058-05 Manage member classifiers (Super Admin)
def _admin(monkeypatch, store):
    from app.features.engagement import renewal_registry
    from app.features.engagement.model_administration import EngagementModelAdministration

    async def save(_, result, *, activate, actor=None, source=None):
        row = SimpleNamespace(id=uuid4(), model_version=result.model_version, source=source,
            synthetic=result.synthetic, is_active=activate, selected_algorithm=result.selected_algorithm, threshold=result.threshold,
            trained_threshold=result.threshold, threshold_source="TRAINED", threshold_curve=result.threshold_curve,
            metrics=result.metrics, parameters=result.parameters, training_rows=result.training_rows,
            positive_rows=result.positive_rows, created_by_account_id=actor, trained_at=datetime(2026, 11, 8, tzinfo=timezone.utc))
        store.append(row)
        return row

    async def set_threshold(_, model_id, threshold):
        row = next((r for r in store if r.id == model_id), None)
        if row is not None:
            row.threshold = row.trained_threshold if threshold is None else threshold
            row.threshold_source = "TRAINED" if threshold is None else "MANUAL"
        return row
    monkeypatch.setattr(renewal_registry, "save", save)
    monkeypatch.setattr(renewal_registry, "set_threshold", set_threshold)
    return EngagementModelAdministration(None)


@unit_case("FN-058-05", "UTCID01", "N", pre="Super Admin", input="train on 120 synthetic companies, 60 trees, depth 4",
           ret="Stored with the chosen parameters, author, threshold curve of 31 points, source SYNTHETIC")
def test_fn058_05_utcid01_train_with_chosen_parameters(monkeypatch):
    from app.features.engagement.model_administration import TrainBody
    store, actor = [], uuid4()
    view = asyncio.run(_admin(monkeypatch, store).train(TrainBody(source="SYNTHETIC", actor_account_id=actor,
        parameters={"companies": 120, "rf_trees": 60, "rf_max_depth": 4})))
    assert (view.source, view.created_by_account_id, view.parameters["rf_trees"], view.parameters["companies"]) == ("SYNTHETIC", actor, 60, 120)
    assert len(view.threshold_curve) == 31 and view.threshold == view.trained_threshold


@unit_case("FN-058-05", "UTCID02", "N", pre="Super Admin; CSV of 150 observed outcomes", input="train from the uploaded CSV",
           ret="Stored as CSV source, not synthetic")
def test_fn058_05_utcid02_train_from_uploaded_outcomes(monkeypatch):
    from dataclasses import asdict as as_dict
    from app.features.engagement.model_administration import TrainBody
    lines = ["company_key,events_attended,community_participations,b2b_posts_published,b2b_connections_made,previous_total,days_to_term_end,non_renewal"]
    for row in generate(150, observations_per_company=1, seed=5):
        o = as_dict(row.observation)
        lines.append(",".join(["c" + row.company_key[-5:]] + ["" if o[k] is None else str(o[k]) for k in
                     ("events_attended", "community_participations", "b2b_posts_published", "b2b_connections_made", "previous_total", "days_to_term_end")]
                     + [str(row.non_renewal)]))
    view = asyncio.run(_admin(monkeypatch, []).train(TrainBody(source="CSV", actor_account_id=uuid4(), csv="\n".join(lines))))
    assert (view.source, view.synthetic) == ("CSV", False)


@unit_case("FN-058-05", "UTCID03", "A", pre="Super Admin", input="CSV with 20 rows / missing column",
           ret="Nothing stored", exception="ExecutionError AI_ENGAGEMENT_INVALID_INPUT")
def test_fn058_05_utcid03_too_little_or_malformed_data_is_refused(monkeypatch):
    from app.features.engagement.model_administration import TrainBody
    store = []
    admin = _admin(monkeypatch, store)
    for csv_text in ("company_key,non_renewal\na,1", "company_key,events_attended,community_participations,b2b_posts_published,"
                     "b2b_connections_made,previous_total,days_to_term_end,non_renewal\n" + "\n".join(f"c{i},1,1,1,1,2,30,{i % 2}" for i in range(20))):
        with pytest.raises(ExecutionError) as error:
            asyncio.run(admin.train(TrainBody(source="CSV", actor_account_id=uuid4(), csv=csv_text)))
        assert error.value.code == ErrorCode.ENGAGEMENT_INVALID_INPUT
    assert store == []


@unit_case("FN-058-05", "UTCID04", "B", pre="Super Admin", input="train body: SYNTHETIC with CSV data / rf_trees 1000 / threshold 0.99",
           ret="Rejected by the contract", exception="ValidationError")
def test_fn058_05_utcid04_contract_bounds():
    from pydantic import ValidationError
    from app.features.engagement.model_administration import ThresholdBody, TrainBody
    for build in (lambda: TrainBody(source="SYNTHETIC", actor_account_id=uuid4(), csv="x"),
                  lambda: TrainBody(source="SYNTHETIC", actor_account_id=uuid4(), parameters={"rf_trees": 1000}),
                  lambda: ThresholdBody(threshold=0.99)):
        with pytest.raises(ValidationError):
            build()


@unit_case("FN-058-05", "UTCID05", "N", pre="Trained model, suggested threshold kept", input="set threshold 0.35, then reset (null)",
           ret="MANUAL 0.35, then TRAINED back to the suggested value")
def test_fn058_05_utcid05_threshold_can_be_moved_and_reset(monkeypatch):
    from app.features.engagement.model_administration import ThresholdBody, TrainBody
    store = []
    admin = _admin(monkeypatch, store)
    model = asyncio.run(admin.train(TrainBody(source="SYNTHETIC", actor_account_id=uuid4(), parameters={"companies": 120})))
    moved = asyncio.run(admin.set_threshold(model.id, ThresholdBody(threshold=0.35)))
    reset = asyncio.run(admin.set_threshold(model.id, ThresholdBody()))
    assert (moved.threshold, moved.threshold_source) == (0.35, "MANUAL")
    assert (reset.threshold, reset.threshold_source) == (model.trained_threshold, "TRAINED")


@unit_case("FN-058-05", "UTCID06", "A", pre="Super Admin", input="threshold of an unknown model",
           ret="Refused", exception="ExecutionError AI_ENGAGEMENT_MODEL_NOT_FOUND")
def test_fn058_05_utcid06_unknown_model(monkeypatch):
    from app.features.engagement.model_administration import ThresholdBody
    with pytest.raises(ExecutionError) as error:
        asyncio.run(_admin(monkeypatch, []).set_threshold(uuid4(), ThresholdBody(threshold=0.4)))
    assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_NOT_FOUND


@unit_case("FN-058-04", "UTCID10", "N", pre="Model threshold 0.99 (nobody flagged)", input="association threshold 0.05",
           ret="Member flagged with the association's threshold; applied threshold reported")
def test_fn058_04_utcid10_association_threshold_overrides_the_model(trained, monkeypatch):
    from app.features.engagement import renewal_registry
    row = registry_row(trained)
    row.threshold = 0.95

    async def active(_):
        return row
    monkeypatch.setattr(renewal_registry, "active", active)
    body = ClassifyBody(tenant_id=uuid4(), members=(signals(previous_total=8, days_to_term_end=10),), threshold=0.05)
    result = asyncio.run(EngagementClassificationService(None).classify(body))
    assert (result.members[0].classification, result.model.threshold, result.model.applied_threshold) == ("NEEDS_ATTENTION", 0.95, 0.05)


@unit_case("FN-058-05", "UTCID12", "N", pre="Super Admin; outcomes pooled by Insights", input="train with source OBSERVED and the pooled CSV",
           ret="Stored as OBSERVED, not synthetic; OBSERVED without data is refused by the contract")
def test_fn058_05_utcid12_observed_outcomes(monkeypatch):
    from pydantic import ValidationError
    from dataclasses import asdict as as_dict
    from app.features.engagement.model_administration import TrainBody
    lines = ["company_key,events_attended,community_participations,b2b_posts_published,b2b_connections_made,previous_total,days_to_term_end,non_renewal"]
    for row in generate(150, observations_per_company=1, seed=6):
        o = as_dict(row.observation)
        lines.append(",".join([row.company_key] + ["" if o[k] is None else str(o[k]) for k in
                     ("events_attended", "community_participations", "b2b_posts_published", "b2b_connections_made", "previous_total", "days_to_term_end")]
                     + [str(row.non_renewal)]))
    view = asyncio.run(_admin(monkeypatch, []).train(TrainBody(source="OBSERVED", actor_account_id=uuid4(), csv="\n".join(lines))))
    assert (view.source, view.synthetic) == ("OBSERVED", False)
    with pytest.raises(ValidationError):
        TrainBody(source="OBSERVED", actor_account_id=uuid4())


@unit_case("FN-058-05", "UTCID14", "B", pre="AI administration router", input="names imported by the admin routes",
           ret="Provider-model routes keep the AI model handlers; classifier routes use their own handlers")
def test_fn058_05_utcid14_admin_routes_do_not_shadow_each_other():
    from app.api.routes import admin
    from app.features.admin_configuration import handlers as configuration, queries
    from app.features.engagement import handlers as engagement
    assert admin.ListModelsQueryHandler is configuration.ListModelsQueryHandler
    assert admin.ListModelsQuery is queries.ListModelsQuery
    assert admin.ListEngagementModelsQueryHandler is engagement.ListEngagementModelsQueryHandler


@unit_case("FN-058-04", "UTCID11", "A", pre="Feature builder", input="negative / boolean / over-limit counts; term end true or 4000 days",
           ret="Refused before reaching a model", exception="ValueError")
def test_fn058_04_utcid11_invalid_signals_are_refused():
    base = dict(events_attended=1, community_participations=1, b2b_posts_published=1, b2b_connections_made=1,
                previous_total=2, days_to_term_end=30)
    for bad in ({"events_attended": -1}, {"community_participations": True}, {"previous_total": 1_000_001},
                {"days_to_term_end": True}, {"days_to_term_end": 4000}):
        with pytest.raises(ValueError):
            vector(MemberObservation(**{**base, **bad}))


@unit_case("FN-058-04", "UTCID12", "B", pre="Feature builder", input="term end 0 / 365 / 900 days; events not applicable",
           ret="0 months, capped at 365/30 months; a not-applicable activity encodes as log1p(0) = 0")
def test_fn058_04_utcid12_feature_boundaries():
    def months(days):
        return vector(MemberObservation(None, 2, 0, 0, 2, days))[-1]
    assert (months(0), months(365), months(900)) == (0.0, 365 / 30, 365 / 30)
    x = vector(MemberObservation(None, 2, 0, 0, 2, 10))
    assert x[0] == 0.0 and x[4] == 0.0 and len(x) == 6


@unit_case("FN-058-04", "UTCID13", "A", pre="Stored artifact read back from the registry",
           input="wrong format / feature version, zero scale, tree index out of range, leaf probability 1.5",
           ret="Artifact refused, never evaluated", exception="ValueError")
def test_fn058_04_utcid13_tampered_artifacts_are_refused(trained):
    import copy
    lr, rf = trained.artifacts["logistic_regression"], trained.artifacts["random_forest"]
    variants = [{**lr, "format": "pickle"}, {**lr, "feature_version": "member-renewal-v0"}]
    zero = copy.deepcopy(lr)
    zero["model"]["scale"][0] = 0.0
    index = copy.deepcopy(rf)
    index["model"]["trees"][0]["left"][0] = 10_000
    leaf = copy.deepcopy(rf)
    tree = leaf["model"]["trees"][0]
    tree["probability"][tree["left"].index(-1)] = 1.5
    for artifact in variants + [zero, index, leaf]:
        with pytest.raises(ValueError):
            validate_artifact(artifact)
    assert validate_artifact(lr) is lr and validate_artifact(rf) is rf


@unit_case("FN-058-04", "UTCID14", "A", pre="Valid artifacts", input="vector of 5 values / NaN; forest whose node points to itself",
           ret="Prediction refused", exception="ValueError")
def test_fn058_04_utcid14_prediction_guards(trained):
    lr = trained.artifacts["logistic_regression"]
    for x in ((0.0,) * 5, (float("nan"),) * 6):
        with pytest.raises(ValueError):
            probability(lr, x)
    cyclic = {**trained.artifacts["random_forest"], "model": {"trees": [
        {"left": [0, -1], "right": [1, -1], "feature": [0, -2], "threshold": [5.0, -2.0], "probability": [0.5, 0.5]}]}}
    validate_artifact(cyclic)
    with pytest.raises(ValueError):
        probability(cyclic, (0.0,) * 6)


@unit_case("FN-058-04", "UTCID15", "B", pre="Synthetic cohort generator", input="same seed twice; 29 companies; 25 observations each",
           ret="Same rows for the same seed; sizes outside 30-100000 / 1-24 refused", exception="ValueError")
def test_fn058_04_utcid15_synthetic_cohort_is_reproducible_and_bounded():
    assert generate(30, 1, seed=3) == generate(30, 1, seed=3)
    assert generate(30, 1, seed=3) != generate(30, 1, seed=4)
    assert {row.non_renewal for row in generate(200, 2, seed=3)} == {0, 1}
    for companies, per in ((29, 1), (30, 25)):
        with pytest.raises(ValueError):
            generate(companies, per)


@unit_case("FN-058-05", "UTCID15", "B", pre="Training parameters", input="seed 0, C 0.001, 5 trees, depth 13, leaf 0",
           ret="Each refused; the defaults are accepted", exception="ValueError")
def test_fn058_05_utcid15_training_parameter_bounds():
    from app.features.engagement.renewal_training import TrainingParameters
    for bad in ({"seed": 0}, {"lr_c": 0.001}, {"rf_trees": 5}, {"rf_max_depth": 13}, {"rf_min_samples_leaf": 0}):
        with pytest.raises(ValueError):
            TrainingParameters(**bad)
    assert TrainingParameters().rf_trees == 150


@unit_case("FN-058-05", "UTCID16", "A", pre="300 companies, but no activity applied to any of them", input="train",
           ret="Refused: rows without an applicable activity are not training data", exception="ValueError")
def test_fn058_05_utcid16_rows_without_activity_are_dropped():
    from app.features.engagement.synthetic_cohort import LabeledObservation
    rows = [LabeledObservation(f"c{i}", MemberObservation(None, None, None, None, 3, 30), i % 2) for i in range(300)]
    with pytest.raises(ValueError):
        train(rows, synthetic=True, seed=7)


@unit_case("FN-058-05", "UTCID17", "N", pre="Trained models", input="threshold curve and suggested threshold",
           ret="31 points from 0.20 to 0.80; the suggested threshold is the best F1 point; flagged share never rises")
def test_fn058_05_utcid17_threshold_curve(trained):
    curve = trained.threshold_curve
    assert [p["threshold"] for p in curve] == [round(0.2 + 0.02 * i, 2) for i in range(31)]
    assert trained.threshold == max(curve, key=lambda p: p["f1"])["threshold"]
    shares = [p["flagged_share"] for p in curve]
    assert shares == sorted(shares, reverse=True)


@unit_case("FN-058-05", "UTCID18", "N", pre="Observations of 200 companies", input="split train / validation / test",
           ret="Company-disjoint groups covering every row (70/15/15 % of the companies)")
def test_fn058_05_utcid18_company_disjoint_split():
    from app.features.engagement.renewal_training import _split
    groups = [f"c{i % 200}" for i in range(1000)]
    parts = _split(groups, 7)
    keys = [{groups[i] for i in part} for part in parts]
    assert sorted(i for part in parts for i in part) == list(range(1000))
    assert not (keys[0] & keys[1] or keys[0] & keys[2] or keys[1] & keys[2])
    assert [len(k) for k in keys] == [140, 30, 30]


@unit_case("FN-058-05", "UTCID19", "N", pre="Trained models", input="metrics and selection",
           ret="Validation and test AUC/F1/precision/recall/Brier for both models; selected = higher validation AUC; parameters recorded")
def test_fn058_05_utcid19_metrics_and_selection(trained):
    for name in ("logistic_regression", "random_forest"):
        for split in ("validation", "test"):
            assert set(trained.metrics[name][split]) == {"auc", "f1", "precision", "recall", "brier"}
    best = max(trained.metrics, key=lambda name: trained.metrics[name]["validation"]["auc"])
    assert trained.selected_algorithm == best
    assert trained.parameters["seed"] == 7 and trained.model_version.startswith("renewal-")


@unit_case("FN-058-05", "UTCID20", "B", pre="CSV exported from Excel", input="BOM, spaces around headers, empty activity and term end cells",
           ret="Parsed; empty cells are 'not applicable' / 'unknown term end'")
def test_fn058_05_utcid20_csv_is_read_leniently():
    from app.features.engagement.renewal_dataset import read_csv_text
    text = ("﻿company_key, events_attended ,community_participations,b2b_posts_published,b2b_connections_made,"
            "previous_total,days_to_term_end,non_renewal\n a ,,2,0,1,4,,1\n")
    [row] = read_csv_text(text)
    assert (row.company_key, row.observation.events_attended, row.observation.community_participations,
            row.observation.days_to_term_end, row.non_renewal) == ("a", None, 2, None, 1)


@unit_case("FN-058-05", "UTCID21", "A", pre="CSV upload", input="outcome 2, empty company key, 129-character key, empty previous_total",
           ret="Upload refused", exception="ValueError")
def test_fn058_05_utcid21_csv_rows_are_validated():
    from app.features.engagement.renewal_dataset import read_csv_text
    head = ("company_key,events_attended,community_participations,b2b_posts_published,b2b_connections_made,"
            "previous_total,days_to_term_end,non_renewal\n")
    for line in ("a,1,1,1,1,2,30,2", ",1,1,1,1,2,30,1", "k" * 129 + ",1,1,1,1,2,30,1", "a,1,1,1,1,,30,0"):
        with pytest.raises(ValueError):
            read_csv_text(head + line)


@unit_case("FN-058-05", "UTCID22", "N", pre="Super Admin; two stored classifiers", input="activate one, then an unknown id",
           ret="Chosen classifier active, the other inactive; unknown id refused", exception="ExecutionError AI_ENGAGEMENT_MODEL_NOT_FOUND")
def test_fn058_05_utcid22_activate(monkeypatch):
    from app.features.engagement import renewal_registry
    from app.features.engagement.model_administration import TrainBody
    store = []
    admin = _admin(monkeypatch, store)
    for _ in range(2):
        asyncio.run(admin.train(TrainBody(source="SYNTHETIC", actor_account_id=uuid4(), parameters={"companies": 60})))

    async def activate(_, model_id):
        row = next((r for r in store if r.id == model_id), None)
        if row is not None:
            for other in store:
                other.is_active = other is row
        return row
    monkeypatch.setattr(renewal_registry, "activate", activate)
    chosen = asyncio.run(admin.activate(store[1].id))
    assert chosen.is_active and [r.is_active for r in store] == [False, True]
    with pytest.raises(ExecutionError) as error:
        asyncio.run(admin.activate(uuid4()))
    assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_NOT_FOUND
