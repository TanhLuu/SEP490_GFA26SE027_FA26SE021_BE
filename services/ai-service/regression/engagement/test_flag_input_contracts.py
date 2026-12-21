"""Schema failures occur before a training or classification handler is invoked."""

from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.features.engagement.classification_schemas import ClassifyBody, MemberSignals
from app.features.engagement.model_administration import TrainBody


def test_duplicate_subjects_are_rejected_before_classification():
    item = MemberSignals(subject_id=uuid4(), previous_total=0)
    with pytest.raises(ValidationError, match="Repeated subject"):
        ClassifyBody(tenant_id=uuid4(), members=[item, item])


@pytest.mark.parametrize("field", ["events_attended", "previous_total", "older_total", "days_to_term_end"])
def test_boolean_is_not_an_activity_count(field):
    with pytest.raises(ValidationError):
        MemberSignals(subject_id=uuid4(), **{"previous_total": 0, field: True})


@pytest.mark.parametrize("extra", [{"csv": "x"}, {"parameters": {"companies": 49}}])
def test_synthetic_request_out_of_contract_is_rejected(extra):
    with pytest.raises(ValidationError):
        TrainBody(source="SYNTHETIC", actor_account_id=uuid4(), **extra)
