import asyncio
import json
from contextlib import asynccontextmanager
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

import pytest
from sqlalchemy.dialects import postgresql

from app.core.config import Settings
from app.core.errors import ExecutionError, ErrorCode
from app.features.matching.schemas import MatchRequest, PreparedMatch
from app.features.matching.matching_service import MatchingService
from app.features.matching.product_relevance import (
    ProductFitValidator, compatible_rows, category_compatible, product_evidence, product_label, MAX_EVIDENCE_BYTES,
    product_fit_messages,
)


def prepared(**changes):
    request = MatchRequest(**(dict(owner_company_id=uuid4(), tenant_id=uuid4(), subject_type='NEED',
        external_subject_id='ink', subject_version='1', query_text='Water based printing ink',
        subject_direction='BUY', category_code='CHEM_INK', parent_category_code='CHEM') | changes))
    return PreparedMatch(request, request.query_text, 10)


@pytest.mark.parametrize('content', ['{}', '{"compatible":[1]}', '{"compatible":["true"]}',
    '{"compatible":[]}', '{"compatible":[true,false]}', '{"compatible":[true],"extra":1}',
    '{"compatible":[true],"compatible":[false]}', 'null'])
def test_invalid_fit_never_becomes_partial_success(content):
    with pytest.raises(ExecutionError) as error:
        ProductFitValidator(1).validate(content)
    assert error.value.code == ErrorCode.INVALID_RESPONSE


def test_evidence_is_utf8_bounded_and_label_drops_only_direction():
    assert product_label('\n SELL: Mực in gốc nước\nQuy cách: an toàn') == 'Mực in gốc nước'
    text = product_evidence('Mực in đóng gói ' * 100)
    assert len(text.encode('utf-8')) <= MAX_EVIDENCE_BYTES
    assert '\ufffd' not in text


def test_pair_evidence_fits_local_context_without_dropping_product_requirements():
    from app.features.execution.prompt_window import fit_messages
    payload = dict(subject=dict(direction='BUY', text=product_evidence('A' * 10000)),
        candidates=[dict(direction='SELL', text=product_evidence('B' * 10000))])
    messages = product_fit_messages(payload)
    model = SimpleNamespace(model_kind='CHAT', context_window=8192, max_output_tokens=128)
    assert fit_messages(messages, model) == messages


def test_known_categories_must_agree_but_missing_categories_need_semantic_verification():
    request = prepared().request
    assert not category_compatible(request, 'CHEM_ADHESIVE', 'CHEM')
    assert not category_compatible(request, None, 'FOOD')
    assert category_compatible(request, 'CHEM_INK', 'CHEM')
    assert category_compatible(request, None, None)


def test_sql_preserves_tenant_active_opposite_post_and_category_filters():
    query = str(MatchingService(None, Settings()).units(prepared()).compile(dialect=postgresql.dialect()))
    for fragment in ('tenant_id =', 'is_active IS true', 'expires_at', 'direction =', 'external_post_id IS NOT NULL',
            'category_code IS NULL', 'parent_category_code IS NULL', 'product_content'):
        assert fragment in query


@pytest.mark.asyncio
async def test_high_cosine_is_not_product_eligibility_and_legacy_metadata_is_verified(monkeypatch):
    execution = SimpleNamespace(execute=AsyncMock(side_effect=[SimpleNamespace(content='{"compatible":[false]}'),
        SimpleNamespace(content='{"compatible":[true]}')]))
    monkeypatch.setattr('app.features.execution.service.create_execution_service', lambda *_: execution)
    unrelated_category = dict(score=.99, category_code='FOOD', product_content='Frozen food')
    unrelated_product = dict(score=.98, category_code='CHEM_INK', product_content='Adhesive for packaging')
    valid_legacy = dict(score=.8, product_content='Mực in gốc nước cho bao bì')
    result = await compatible_rows(None, Settings(), prepared(), [unrelated_category, unrelated_product, valid_legacy])
    assert result == [valid_legacy]
    assert execution.execute.await_count == 2
    for call in execution.execute.await_args_list:
        payload = json.loads(call.args[0].messages[-1].content)
        assert len(payload['candidates']) == 1
        assert call.args[0].capability == 'recommendation.product-fit'


@pytest.mark.asyncio
@pytest.mark.parametrize('error', [ExecutionError(ErrorCode.UNAVAILABLE), asyncio.CancelledError()])
async def test_provider_failure_or_cancel_never_publishes_empty_success(monkeypatch, error):
    execution = SimpleNamespace(execute=AsyncMock(side_effect=error))
    monkeypatch.setattr('app.features.execution.service.create_execution_service', lambda *_: execution)
    with pytest.raises(type(error)):
        await compatible_rows(None, Settings(), prepared(), [dict(product_content='Ink')])


@pytest.mark.asyncio
async def test_lexical_fallback_verifies_outside_snapshot_before_best_post_selection(monkeypatch):
    active = False
    company = uuid4()
    def row(score, content):
        return dict(candidate_id=company, external_candidate_id='b2b:company', candidate_type='COMPANY',
            source_version='1', display_name='Supplier', profile_sha256='hash', score=score,
            unit_id=uuid4(), matched_post_id=str(uuid4()), matched_post_version=1, product_content=content)
    wrong, right = row(.99, 'Packaging adhesive'), row(.7, 'Water based printing ink')
    result = SimpleNamespace(mappings=lambda: SimpleNamespace(all=lambda: [wrong, right]))
    @asynccontextmanager
    async def sessions():
        nonlocal active
        active = True
        try:
            yield SimpleNamespace(execute=AsyncMock(return_value=result))
        finally:
            active = False
    service = MatchingService(SimpleNamespace(sessions=sessions), Settings())
    monkeypatch.setattr(service, 'pool', AsyncMock(return_value=('snapshot',)))
    async def verify(*args):
        assert not active
        assert args[-1] == [wrong, right]
        return [right]
    monkeypatch.setattr('app.features.matching.matching_service.compatible_rows', verify)
    pool, ranked = await service.lexical_snapshot(prepared())
    assert pool == ('snapshot',)
    assert len(ranked) == 1
    assert ranked[0].matched_post_id == right['matched_post_id']
