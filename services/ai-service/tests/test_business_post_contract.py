from uuid import uuid4
import pytest
from pydantic import ValidationError
from app.schemas.matching import MatchRequest

def test_matching_accepts_only_business_posts():
    values = dict(tenant_id=uuid4(), external_subject_id=str(uuid4()), subject_version='1', query_text='Muốn mua giải pháp ERP')
    assert MatchRequest(**values, subject_type='NEED', owner_company_id=uuid4()).subject_type == 'NEED'
    with pytest.raises(ValidationError):
        MatchRequest(**values, subject_type='OPPORTUNITY', owner_company_id=uuid4())
