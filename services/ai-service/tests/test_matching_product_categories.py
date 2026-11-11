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


@unit_case('FN-036-01', 'UTCID57', 'N', pre='Categorized query', input='Same leaf', ret='Leaf bonus 0.15', exception='None', log='None')
def test_fn036_01_utcid57_same_leaf_bonus():
    assert category_bonus(request(), 'FOOD_COFFEE', 'FOOD') == 0.15


@unit_case('FN-036-01', 'UTCID58', 'N', pre='Categorized query', input='Different leaf, same parent', ret='Parent bonus 0.05', exception='None', log='None')
def test_fn036_01_utcid58_same_parent_bonus():
    assert category_bonus(request(), 'FOOD_GRAIN', 'FOOD') == 0.05


@unit_case('FN-036-01', 'UTCID59', 'N', pre='Legacy request', input='No category metadata', ret='Original score retained', exception='None', log='None')
def test_fn036_01_utcid59_old_request_unchanged():
    body = request(category_code=None, parent_category_code=None)
    assert category_score(0.72, body, 'FOOD_COFFEE', 'FOOD') == 0.72


@unit_case('FN-036-01', 'UTCID60', 'A', pre='Unrelated categories', input='Different leaf and parent', ret='No category bonus', exception='None', log='None')
def test_fn036_01_utcid60_unrelated_has_no_bonus():
    assert category_bonus(request(), 'METAL_STEEL', 'METAL') == 0
    assert category_score(0.72, request(), 'METAL_STEEL', 'METAL') == 0.72


@unit_case('FN-036-01', 'UTCID61', 'N', pre='One candidate has two posts', input='Slightly weaker same-leaf post', ret='Matching post evidence wins', exception='None', log='None')
def test_fn036_01_utcid61_best_evidence_uses_category():
    candidate = uuid4()
    base = dict(candidate_id=candidate, external_candidate_id='supplier', candidate_type='COMPANY', source_version='1', display_name='Supplier', profile_sha256='a'*64)
    preferred = uuid4()
    rows = [base | dict(score=0.5, unit_id=uuid4(), category_code='METAL_STEEL', parent_category_code='METAL'),
            base | dict(score=0.4, unit_id=preferred, category_code='FOOD_COFFEE', parent_category_code='FOOD')]
    result = MatchingService(None, None).best(rows, PreparedMatch(request(), 'Coffee', 10))
    assert len(result) == 1 and result[0].matched_unit_id == preferred


@unit_case('FN-036-01', 'UTCID62', 'N', pre='Categorized query; strong legacy candidate', input='Uncategorized candidate has stronger evidence', ret='Legacy candidate can still rank first', exception='None', log='None')
def test_fn036_01_utcid62_uncategorized_not_filtered():
    assert category_score(0.9, request(), None, None) > category_score(0.1, request(), 'FOOD_COFFEE', 'FOOD')


@unit_case('FN-036-01', 'UTCID63', 'N', pre='Same post text', input='Only category changes', ret='Unit identity changes for reembedding', exception='None', log='None')
def test_fn036_01_utcid63_category_changes_unit_hash():
    first = MatchUnitText('POST', 'SELL', 'post', 'Goods', category_code='FOOD_COFFEE')
    changed = MatchUnitText('POST', 'SELL', 'post', 'Goods', category_code='FOOD_GRAIN')
    assert first.content_sha256 != changed.content_sha256
    assert MatchUnitText('POST', 'SELL', 'post', 'Goods').content_sha256 == sha256(b'Goods').hexdigest()


@unit_case('FN-036-01', 'UTCID64', 'N', pre='Legacy projection object', input='Post without new fields', ret='Projection remains accepted', exception='None', log='None')
def test_fn036_01_utcid64_old_projection_accepted():
    post = SimpleNamespace(external_post_id=uuid4(), direction='SELL', content='Goods', post_version=1)
    units = split_projection('Company', [post])
    assert units[1].category_code is None and units[1].parent_category_code is None


@unit_case('FN-036-01', 'UTCID65', 'A', pre='Structured projection', input='Malformed category code', ret='Validation rejects payload', exception='ValidationError', log='None')
def test_fn036_01_utcid65_bad_code_rejected():
    with pytest.raises(ValidationError):
        CandidatePostProjection(external_post_id=uuid4(), direction='SELL', post_version=1, content='Goods', category_code='bad-code')


@unit_case('FN-036-01', 'UTCID66', 'N', pre='Category hint in request', input='Build candidate SQL', ret='No category exclusion in eligibility predicates', exception='None', log='None')
def test_fn036_01_utcid66_category_is_not_an_eligibility_filter():
    prepared = PreparedMatch(request(), 'Coffee', 10)
    from app.models import AiMatchUnit
    statement = MatchingService(None, None).units(prepared, AiMatchUnit.unit_index.label('score'))
    sql = str(statement.compile(dialect=postgresql.dialect()))
    assert 'category_code' not in sql[sql.rfind('WHERE'):]
