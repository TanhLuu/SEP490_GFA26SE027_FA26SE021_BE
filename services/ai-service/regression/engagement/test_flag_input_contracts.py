"""Schema failures occur before the classification handler is invoked."""

from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.features.engagement.classification_schemas import ClassifyBody, MemberSignals


def test_duplicate_subjects_are_rejected_before_classification():
    item = MemberSignals(subject_id=uuid4(), previous_total=0)
    with pytest.raises(ValidationError, match="Repeated subject"):
        ClassifyBody(tenant_id=uuid4(), members=[item, item])


@pytest.mark.parametrize("field", ["events_attended", "previous_total", "older_total", "days_to_term_end"])
def test_boolean_is_not_an_activity_count(field):
    with pytest.raises(ValidationError):
        MemberSignals(subject_id=uuid4(), **{"previous_total": 0, field: True})
