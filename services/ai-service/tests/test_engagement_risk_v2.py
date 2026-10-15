from datetime import datetime, timedelta, timezone
from decimal import Decimal
from uuid import uuid4
import pytest
from pydantic import ValidationError
from app.schemas.engagement_risk import EngagementRiskV2Body
from app.services.engagement_risk import calculate_v2


def signal(code, value, weight, cap, available=True):
    return dict(code=code, label=code, value=value, weight=weight, cap=cap, direction="POSITIVE", available=available)


def body(**changes):
    end = datetime.now(timezone.utc) - timedelta(seconds=1)
    base = dict(tenant_id=uuid4(), company_id=uuid4(), membership_id=uuid4(),
        window_start=end - timedelta(days=30), window_end=end, captured_at=end,
        policy_version="activity-v3:platform:2", base_score=0, low_threshold=70, medium_threshold=40,
        signals=[signal("OWNER_SIGNED_IN", 1, 15, 1), signal("EVENTS_ATTENDED", 3, 10, 3),
            signal("COMMUNITY_PARTICIPATIONS", 2, 5, 2), signal("B2B_POSTS_PUBLISHED", 3, 5, 3),
            signal("B2B_CONNECTIONS_MADE", 3, 10, 3)])
    return EngagementRiskV2Body(**{**base, **changes})


def test_five_criteria_total_one_hundred_and_caps_prevent_spam():
    score, risk, explanation, contributions, maximum = calculate_v2(body())
    assert (score, risk, maximum) == (Decimal("100.00"), "LOW", 100)
    assert sum(c["points"] for c in contributions) == 100
    assert "100/100" in explanation
    spam = [dict(s, value=1000) for s in body().model_dump()["signals"]]
    assert calculate_v2(body(signals=spam))[0] == 100


def test_no_activity_is_zero_only_when_opportunities_exist():
    zero = [dict(s, value=0) for s in body().model_dump()["signals"]]
    assert calculate_v2(body(signals=zero))[:2] == (0, "HIGH")


def test_unavailable_criteria_are_excluded_from_denominator():
    signals = [signal("OWNER_SIGNED_IN", 1, 15, 1), signal("EVENTS_ATTENDED", 3, 10, 3),
        signal("B2B_CONNECTIONS_MADE", 0, 10, 3, False)]
    score, risk, _, contributions, maximum = calculate_v2(body(signals=signals))
    assert (score, risk, maximum) == (100, "LOW", 45)
    assert contributions[-1] == dict(code="B2B_CONNECTIONS_MADE", value=0, points=0, available=False)


@pytest.mark.parametrize("login", [0, 1])
def test_login_alone_does_not_classify_association_engagement(login):
    signals = [signal("OWNER_SIGNED_IN", login, 15, 1), signal("EVENTS_ATTENDED", 0, 10, 3, False)]
    score, risk, _, _, _ = calculate_v2(body(signals=signals))
    assert score is None and risk == "UNKNOWN"


@pytest.mark.parametrize("value,expected", [(0, "HIGH"), (1, "MEDIUM"), (2, "LOW")])
def test_policy_thresholds_classify_normalized_score(value, expected):
    assert calculate_v2(body(signals=[signal("EVENTS_ATTENDED", value, 10, 2)], low_threshold=70, medium_threshold=40))[1] == expected


def test_explanation_is_bounded_with_long_labels():
    signals = [dict(s, label="Hoạt động đã xác minh " * 3) for s in body().model_dump()["signals"]]
    assert len(calculate_v2(body(signals=signals))[2]) <= 512


@pytest.mark.parametrize("changes", [
    {"base_score": 10}, {"medium_threshold": 80}, {"signals": []},
    {"signals": [signal("INVOICES_OVERDUE", 1, 15, 2)]},
    {"signals": [signal("B2B_MEETINGS_HELD", 1, 5, 2)]},
    {"signals": [signal("EVENTS_ATTENDED", 1, 10, 3)] * 2},
    {"signals": [dict(signal("EVENTS_ATTENDED", 1, 10, 3), direction="NEGATIVE")]},
    {"signals": [dict(signal("EVENTS_ATTENDED", 1, 10, 3), available="false")]},
    {"signals": [signal("EVENTS_ATTENDED", -1, 10, 3)]},
    {"signals": [signal("EVENTS_ATTENDED", 1, 10, 0)]},
    {"signals": [signal("EVENTS_ATTENDED", 1, 10, Decimal("0.5"))]},
    {"signals": [signal("EVENTS_ATTENDED", 1, Decimal("0.0001"), 1)]},
    {"signals": [signal("EVENTS_ATTENDED", Decimal("0.5"), 10, 1)]},
    {"window_start": datetime.now(timezone.utc) - timedelta(days=45)},
    {"private_chat": "not accepted"},
])
def test_legacy_policy_private_fields_and_invalid_measurements_are_rejected(changes):
    with pytest.raises(ValidationError):
        body(**changes)
