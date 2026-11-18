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





@unit_case("FN-058-04", "UTCID04", "B", pre="Trained models", input="no activity applied to the member (all counts null)",
           ret="INSUFFICIENT_DATA, no probability")
def test_fn058_04_utcid04_no_applicable_activity_is_insufficient(trained):
    member = classify_member(registry_row(trained), signals(events_attended=None, community_participations=None,
                                                            b2b_posts_published=None, b2b_connections_made=None))
    assert (member.classification, member.probability, member.reasons) == ("INSUFFICIENT_DATA", None, [])



@unit_case("FN-058-04", "UTCID02", "A", pre="Fewer than 30 companies or one outcome only", input="train",
           ret="Refused", exception="ValueError")
def test_fn058_04_utcid02_too_little_data_is_refused():
    rows = [r for r in generate(40, seed=3)][:50]
    with pytest.raises(ValueError):
        train(rows, synthetic=True)


@unit_case("FN-058-04", "UTCID03", "A", pre="No active model in the registry", input="classify one member",
           ret="Refused", exception="ExecutionError AI_ENGAGEMENT_MODEL_UNAVAILABLE")
def test_fn058_04_utcid03_no_active_model(monkeypatch):
    from app.features.engagement import renewal_registry

    async def none(_):
        return None
    monkeypatch.setattr(renewal_registry, "active", none)
    body = ClassifyBody(tenant_id=uuid4(), members=(signals(),))
    with pytest.raises(ExecutionError) as error:
        asyncio.run(EngagementClassificationService(None).classify(body))
    assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_UNAVAILABLE


@unit_case("FN-058-04", "UTCID05", "B", pre="Member with an unknown term end", input="days_to_term_end null",
           ret="Treated as 12 months away")
def test_fn058_04_utcid05_unknown_term_end_is_a_year_away():
    x = vector(MemberObservation(1, 1, None, None, 2, None))
    assert x[-1] == 12.0


@unit_case("FN-058-04", "UTCID06", "B", pre="Trained models; member never offered events", input="quiet member, events not applicable",
           ret="No reason about events")
def test_fn058_04_utcid06_not_applicable_activity_is_never_a_reason(trained):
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


@unit_case("FN-058-02", "UTCID03", "N", pre="Member classified NEEDS_ATTENTION, reason 'Kỳ hội viên kết thúc sau 10 ngày.'",
           input="AI support summary mentions the class and 10 days",
           ret="Facts accepted; numbers from the reasons count as evidence")
def test_fn058_02_utcid03_summary_may_use_the_classification():
    import json
    from app.features.engagement.member_assessment import MemberAssessmentOutputValidator, assessment_facts
    facts = assessment_facts(_facts({"result": "NEEDS_ATTENTION", "reasons": ["Kỳ hội viên kết thúc sau 10 ngày."],
                                     "evaluated_at": "2026-11-08T03:00:00Z"}))
    output = json.dumps({"observations": ["Hội viên đang được mô hình xếp vào nhóm cần quan tâm vì kỳ hội viên kết thúc sau 10 ngày."],
                         "suggested_actions": ["Liên hệ doanh nghiệp trước khi kỳ hội viên kết thúc để trao đổi nhu cầu gia hạn."]},
                        ensure_ascii=False)
    assert "10 ngày" in MemberAssessmentOutputValidator(facts, 1200).validate(output)


@unit_case("FN-058-02", "UTCID08", "A", pre="Facts from Insights", input="model_classification with an unknown result or 4 reasons",
           ret="Refused", exception="ExecutionError AI_ENGAGEMENT_INVALID_INPUT")
def test_fn058_02_utcid08_malformed_classification_is_refused():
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



@unit_case("FN-058-05", "UTCID01", "N", pre="Super Admin; 300 observed outcomes pooled from associations", input="train from observed data",
           ret="Stored as OBSERVED source, not synthetic")
def test_fn058_05_utcid01_train_from_observed_outcomes(monkeypatch):
    from dataclasses import asdict as as_dict
    from datetime import date, timedelta
    from app.features.engagement.model_administration import TrainBody
    lines = ["company_key,events_attended,community_participations,b2b_posts_published,b2b_connections_made,previous_total,days_to_term_end,"
             "non_renewal,observed_on,outcome_source"]
    for i, row in enumerate(generate(300, observations_per_company=1, seed=5)):
        o = as_dict(row.observation)
        lines.append(",".join(["c" + row.company_key[-5:]] + ["" if o[k] is None else str(o[k]) for k in
                     ("events_attended", "community_participations", "b2b_posts_published", "b2b_connections_made", "previous_total", "days_to_term_end")]
                     + [str(row.non_renewal), (date(2026, 1, 1) + timedelta(days=i % 120)).isoformat(), "PAID_MEMBERSHIP_TERMS_V1"]))
    view = asyncio.run(_admin(monkeypatch, []).train(TrainBody(source="OBSERVED", actor_account_id=uuid4(), csv="\n".join(lines))))
    assert (view.source, view.synthetic) == ("OBSERVED", False)


@unit_case("FN-058-05", "UTCID02", "A", pre="Super Admin", input="observed data with 20 rows / missing column",
           ret="Nothing stored", exception="ExecutionError AI_ENGAGEMENT_INVALID_INPUT")
def test_fn058_05_utcid02_too_little_or_malformed_data_is_refused(monkeypatch):
    from app.features.engagement.model_administration import TrainBody
    store = []
    admin = _admin(monkeypatch, store)
    for csv_text in ("company_key,non_renewal\na,1", "company_key,events_attended,community_participations,b2b_posts_published,"
                     "b2b_connections_made,previous_total,days_to_term_end,non_renewal\n" + "\n".join(f"c{i},1,1,1,1,2,30,{i % 2}" for i in range(20))):
        with pytest.raises(ExecutionError) as error:
            asyncio.run(admin.train(TrainBody(source="OBSERVED", actor_account_id=uuid4(), csv=csv_text)))
        assert error.value.code == ErrorCode.ENGAGEMENT_INVALID_INPUT
    assert store == []


@unit_case("FN-058-05", "UTCID06", "B", pre="Super Admin", input="train body: SYNTHETIC with outcome data / unknown source / rf_trees 1000 / threshold 0.99",
           ret="Rejected by the contract", exception="ValidationError")
def test_fn058_05_utcid06_contract_bounds():
    from pydantic import ValidationError
    from app.features.engagement.model_administration import ThresholdBody, TrainBody
    for build in (lambda: TrainBody(source="SYNTHETIC", actor_account_id=uuid4(), csv="x"),
                  lambda: TrainBody(source="FILE", actor_account_id=uuid4(), csv="x"),
                  lambda: TrainBody(source="SYNTHETIC", actor_account_id=uuid4(), parameters={"rf_trees": 1000}),
                  lambda: ThresholdBody(threshold=0.99)):
        with pytest.raises(ValidationError):
            build()



@unit_case("FN-058-05", "UTCID05", "A", pre="Super Admin", input="threshold of an unknown model",
           ret="Refused", exception="ExecutionError AI_ENGAGEMENT_MODEL_NOT_FOUND")
def test_fn058_05_utcid05_unknown_model(monkeypatch):
    from app.features.engagement.model_administration import ThresholdBody
    with pytest.raises(ExecutionError) as error:
        asyncio.run(_admin(monkeypatch, []).set_threshold(uuid4(), ThresholdBody(threshold=0.4)))
    assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_NOT_FOUND


@unit_case("FN-058-04", "UTCID01", "N", pre="Model threshold 0.99 (nobody flagged)", input="association threshold 0.05",
           ret="Member flagged with the association's threshold; applied threshold reported")
def test_fn058_04_utcid01_association_threshold_overrides_the_model(trained, monkeypatch):
    from app.features.engagement import renewal_registry
    row = registry_row(trained)
    row.threshold = 0.95

    async def active(_):
        return row
    monkeypatch.setattr(renewal_registry, "active", active)
    body = ClassifyBody(tenant_id=uuid4(), members=(signals(previous_total=8, days_to_term_end=10),), threshold=0.05)
    result = asyncio.run(EngagementClassificationService(None).classify(body))
    assert (result.members[0].classification, result.model.threshold, result.model.applied_threshold) == ("NEEDS_ATTENTION", 0.95, 0.05)





@unit_case("FN-058-04", "UTCID07", "B", pre="Feature builder", input="term end 0 / 365 / 900 days; events not applicable",
           ret="0 months, capped at 365/30 months; a not-applicable activity encodes as log1p(0) = 0")
def test_fn058_04_utcid07_feature_boundaries():
    def months(days):
        return vector(MemberObservation(None, 2, 0, 0, 2, days))[-1]
    assert (months(0), months(365), months(900)) == (0.0, 365 / 30, 365 / 30)
    x = vector(MemberObservation(None, 2, 0, 0, 2, 10))
    assert x[0] == 0.0 and x[4] == 0.0 and len(x) == 6




@unit_case("FN-058-04", "UTCID08", "B", pre="Synthetic cohort generator", input="same seed twice; 29 companies; 25 observations each",
           ret="Same rows for the same seed; sizes outside 30-100000 / 1-24 refused", exception="ValueError")
def test_fn058_04_utcid08_synthetic_cohort_is_reproducible_and_bounded():
    assert generate(30, 1, seed=3) == generate(30, 1, seed=3)
    assert generate(30, 1, seed=3) != generate(30, 1, seed=4)
    assert {row.non_renewal for row in generate(200, 2, seed=3)} == {0, 1}
    for companies, per in ((29, 1), (30, 25)):
        with pytest.raises(ValueError):
            generate(companies, per)



@unit_case("FN-058-05", "UTCID04", "A", pre="300 companies, but no activity applied to any of them", input="train",
           ret="Refused: rows without an applicable activity are not training data", exception="ValueError")
def test_fn058_05_utcid04_rows_without_activity_are_dropped():
    from app.features.engagement.synthetic_cohort import LabeledObservation
    rows = [LabeledObservation(f"c{i}", MemberObservation(None, None, None, None, 3, 30), i % 2) for i in range(300)]
    with pytest.raises(ValueError):
        train(rows, synthetic=True, seed=7)





@unit_case("FN-058-05", "UTCID08", "B", pre="Observed outcomes from Insights", input="BOM, spaces around headers, empty activity and term end cells",
           ret="Parsed; empty cells are 'not applicable' / 'unknown term end'")
def test_fn058_05_utcid08_observed_outcomes_are_read_leniently():
    from app.features.engagement.renewal_dataset import read_csv_text
    text = ("\ufeffcompany_key, events_attended ,community_participations,b2b_posts_published,b2b_connections_made,"
            "previous_total,days_to_term_end,non_renewal,observed_on,outcome_source\n a ,,2,0,1,4,,1,2026-01-01,PAID_MEMBERSHIP_TERMS_V1\n")
    [row] = read_csv_text(text)
    assert (row.company_key, row.observation.events_attended, row.observation.community_participations,
            row.observation.days_to_term_end, row.non_renewal) == ("a", None, 2, None, 1)


