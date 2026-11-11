from hashlib import sha256
from types import SimpleNamespace
from uuid import uuid4

import pytest
from pydantic import ValidationError
from sqlalchemy.dialects import postgresql

from app.features.matching.schemas import CandidatePostProjection, MatchRequest, PreparedMatch
from app.features.matching.match_units import MatchUnitText, split_projection
from app.features.matching.matching_service import MatchingService, category_bonus, category_score
from tests.report5 import unit_case


def request(**changes):
    values = dict(owner_company_id=uuid4(), tenant_id=uuid4(), subject_type='NEED', external_subject_id='post',
        subject_version='1', query_text='Coffee', subject_direction='BUY', category_code='FOOD_COFFEE', parent_category_code='FOOD')
    return MatchRequest(**(values | changes))


@unit_case('FN-036-01', 'UTCID19', 'N', pre='Categorized query', input='Same leaf', ret='Leaf bonus 0.15', exception='None', log='None')
def test_fn036_01_utcid19_same_leaf_bonus():
    assert category_bonus(request(), 'FOOD_COFFEE', 'FOOD') == 0.15


@unit_case('FN-036-01', 'UTCID20', 'N', pre='Categorized query; strong legacy candidate', input='Uncategorized candidate has stronger evidence', ret='Legacy candidate can still rank first', exception='None', log='None')
def test_fn036_01_utcid20_uncategorized_not_filtered():
    assert category_score(0.9, request(), None, None) > category_score(0.1, request(), 'FOOD_COFFEE', 'FOOD')
