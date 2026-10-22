"""A7 contract: optional renewal facts on the v2 body stay backward compatible."""
from datetime import datetime, timedelta, timezone
import json
from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.schemas.engagement_risk import EngagementRiskV2Body
from app.services.engagement_features import FEATURE_NAMES, FEATURE_VERSION
from app.services.engagement_renewal_labels import RENEWAL_TARGET
from app.services.engagement_risk import calculate_probability
from app.services.recommendation_service import hash_json


def payload(**changes):
    end = datetime.now(timezone.utc) - timedelta(seconds=1)
    base = dict(tenant_id=str(uuid4()), company_id=str(uuid4()), membership_id=str(uuid4()),
        window_start=(end - timedelta(days=30)).isoformat(), window_end=end.isoformat(), captured_at=end.isoformat(),
        policy_version="activity-v3:platform:2", base_score=0, low_threshold=70, medium_threshold=40,
        signals=[dict(code="EVENTS_ATTENDED", label="Sự kiện", value=1, weight=10, cap=3, direction="POSITIVE", available=True)])
    return {**base, **changes}


def legacy_fingerprint(body):
    dumped = body.model_dump(mode="json")
    for name in ("membership_ends_at", "membership_already_renewed"):
        dumped.pop(name)
    return hash_json({"version": "v", **dumped})


def test_legacy_body_is_valid_and_keeps_its_fingerprint():
    body = EngagementRiskV2Body.model_validate(payload())
    assert body.membership_ends_at is None and body.membership_already_renewed is False
    assert hash_json({"version": "v", **body.fingerprint_payload()}) == legacy_fingerprint(body)


def test_explicit_metadata_enters_the_fingerprint():
    raw = payload()
    legacy = EngagementRiskV2Body.model_validate(raw)
    ends = (datetime.fromisoformat(raw["window_end"]) + timedelta(days=10)).isoformat()
    sent = [EngagementRiskV2Body.model_validate({**raw, **extra}) for extra in
            ({"membership_already_renewed": False}, {"membership_ends_at": ends},
             {"membership_ends_at": ends, "membership_already_renewed": True})]
    prints = {hash_json(b.fingerprint_payload()) for b in [legacy, *sent]}
    # Same idempotency key with different renewal facts must not replay as the same request.
    assert len(prints) == 4


def test_renewal_fields_are_strict():
    invalid_facts = [
        {"membership_ends_at": "2025-10-01T07:00:00+07:00"},
        {"membership_ends_at": "2025-10-01T00:00:00"},
        {"membership_already_renewed": "true"},
        {"membership_already_renewed": 1},
        {"membership_already_renewed": None},
    ]
    for extra in invalid_facts:
        with pytest.raises(ValidationError):
            EngagementRiskV2Body.model_validate(payload(**extra))


def test_membership_end_is_normalized_to_utc():
    body = EngagementRiskV2Body.model_validate(payload(membership_ends_at="2025-10-01T00:00:00Z"))
    assert body.membership_ends_at == datetime(2025, 10, 1, tzinfo=timezone.utc)


@pytest.fixture
def renewal_model(tmp_path, monkeypatch):
    artifact = dict(format="bizconnect-engagement-json-v1", feature_version=FEATURE_VERSION, feature_names=list(FEATURE_NAMES),
        model_version="engagement-ml-renewal-test", label_horizon_days=30, synthetic_only=False, prediction_target=RENEWAL_TARGET,
        model=dict(kind="logistic_regression", coefficients=[0.] * len(FEATURE_NAMES), intercept=0.,
                   mean=[0.] * len(FEATURE_NAMES), scale=[1.] * len(FEATURE_NAMES)))
    path = tmp_path / "model.json"
    path.write_text(json.dumps(artifact), encoding="utf-8")
    monkeypatch.setenv("ENGAGEMENT_MODEL_FILE", str(path))


def test_renewal_model_predicts_only_with_due_unpaid_term(renewal_model):
    raw = payload()
    ends = (datetime.fromisoformat(raw["window_end"]) + timedelta(days=10)).isoformat()
    due = calculate_probability(EngagementRiskV2Body.model_validate({**raw, "membership_ends_at": ends}))
    assert (due.probability, due.status) == (.5, "PREDICTED")
    for extra in ({}, {"membership_ends_at": ends, "membership_already_renewed": True}):
        result = calculate_probability(EngagementRiskV2Body.model_validate({**raw, **extra}))
        assert (result.probability, result.status) == (None, "RULES_ONLY")
