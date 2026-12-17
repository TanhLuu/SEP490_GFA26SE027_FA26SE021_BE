import pytest
from contextlib import nullcontext
from types import SimpleNamespace
from uuid import uuid4

from app.core.errors import ErrorCode, ExecutionError
from app.features.matching import product_relevance
from app.features.matching.product_relevance import (
    ProductFitValidator, category_compatible, equipment_mismatch, product_evidence, trade_pair, trade_text,
)


@pytest.mark.parametrize(('first', 'second'), [
    ('nửa lít', '500 ml'), ('0,75 lít', '750ml'), ('1.5 kg', '1500 g'), ('2 liters', '2000 ml')
])
def test_equivalent_units(first, second):
    assert trade_text(first, 'BUY') == trade_text(second, 'SELL')


def test_units_do_not_erase_differences_or_rewrite_product_codes():
    assert trade_text('Chai 500ml', 'BUY') != trade_text('Chai 250ml', 'SELL')
    assert trade_text('Mã A500L', 'BUY') == 'Mã A500L'


def test_both_directions_preserve_specifications_in_buyer_first_order():
    first = trade_pair('BUY', 'Chai 0,5 lít\nBUY\nThủy tinh', 'SELL: Chai 500 ml\nNhựa')
    second = trade_pair('SELL', 'Chai 500 ml\nSELL\nNhựa', 'BUY: Chai 0,5 lít\nThủy tinh')
    assert first == second == ('Chai 500 ml\nThủy tinh', 'Chai 500 ml\nNhựa')


def test_equipment_is_not_the_product_it_processes():
    assert equipment_mismatch('Máy đóng hộp', 'Hộp giấy')
    assert not equipment_mismatch('Máy đóng hộp', 'Thiết bị đóng hộp tự động')


def test_long_evidence_keeps_both_the_product_header_and_final_requirements():
    text = 'Thùng carton 5 lớp\nQuy cách sản phẩm: chịu tải 20 kg\n' + 'mô tả chung ' * 700 + 'Yêu cầu cuối: chống ẩm cấp X7'

    evidence = product_evidence(text)

    assert len(evidence.encode('utf-8')) <= product_relevance.MAX_EVIDENCE_BYTES
    assert evidence.startswith('Thùng carton 5 lớp\nQuy cách sản phẩm: chịu tải 20 kg')
    assert 'lược phần giữa' in evidence
    assert evidence.endswith('Yêu cầu cuối: chống ẩm cấp X7')


def test_known_conflicting_product_categories_are_rejected():
    request = SimpleNamespace(category_code='BOX', parent_category_code='PACKAGING')

    assert not category_compatible(request, 'FILM', 'PACKAGING')
    assert category_compatible(request, None, 'PACKAGING')


@pytest.mark.parametrize('content', [
    '{"compatible": [1]}',
    '{"compatible": [true, false]}',
    '{"compatible": [true], "reason": "same industry"}',
    '{"compatible": [true, true]}',
])
def test_product_fit_contract_rejects_untrusted_or_misaligned_answers(content):
    with pytest.raises(ExecutionError) as error:
        ProductFitValidator(1).validate(content)
    assert error.value.code == ErrorCode.INVALID_RESPONSE


def test_product_fit_contract_accepts_only_an_exact_boolean_list():
    assert ProductFitValidator(2).validate('{"compatible":[true,false]}') == '{"compatible":[true,false]}'


def _matching_request():
    request = SimpleNamespace(
        subject_direction='BUY', tenant_id=uuid4(), external_subject_id='need-1',
        category_code=None, parent_category_code=None,
    )
    prepared = SimpleNamespace(request=request, query_text='Thùng carton 5 lớp\nBUY\nQuy cách sản phẩm: 60x40 cm')
    row = {
        'product_content': 'SELL: Thùng carton 5 lớp\nQuy cách sản phẩm: 60x40 cm',
        'category_code': None, 'parent_category_code': None,
    }
    return prepared, row


@pytest.mark.asyncio
async def test_identical_product_pairs_are_checked_once_per_request(monkeypatch):
    calls = []

    class Execution:
        async def execute(self, *args, **kwargs):
            calls.append(1)
            return SimpleNamespace(content='{"compatible":[true]}')

    monkeypatch.setattr('app.features.execution.service.create_execution_service', lambda *_: Execution())
    monkeypatch.setattr('app.providers.capacity.admitted', lambda *_args, **_kwargs: nullcontext())
    prepared, row = _matching_request()

    result = await product_relevance.compatible_rows(
        SimpleNamespace(redis_cache=None), SimpleNamespace(redis_matching_seconds=0), prepared, [row, dict(row)],
    )

    assert len(calls) == 1
    assert result == [row, row]


@pytest.mark.asyncio
async def test_pair_decision_cache_avoids_repeating_product_fit_inference(monkeypatch):
    calls = []

    class SessionContext:
        async def __aenter__(self):
            return object()

        async def __aexit__(self, *_):
            return False

    class Cache:
        usable = True

        async def ticket(self, tenant, feature, identity):
            assert feature == 'matching'
            assert identity['kind'] == 'product-fit-decision-v1'
            return identity['pair_sha256']

        async def get(self, ticket):
            return True

        async def put(self, *args):
            raise AssertionError('a cache hit must not be rewritten')

    class Execution:
        async def execute(self, *args, **kwargs):
            calls.append(1)
            return SimpleNamespace(content='{"compatible":[false]}')

    monkeypatch.setattr('app.features.execution.service.create_execution_service', lambda *_: Execution())
    monkeypatch.setattr('app.providers.capacity.admitted', lambda *_args, **_kwargs: nullcontext())
    monkeypatch.setattr('app.core.cache.cache_manifest.model_manifest', _async_value({'model': 'test-chat'}))
    monkeypatch.setattr('app.features.entitlement.service.require_entitlement', _async_value(object()))
    prepared, row = _matching_request()
    database = SimpleNamespace(redis_cache=Cache(), sessions=lambda: SessionContext())

    result = await product_relevance.compatible_rows(
        database, SimpleNamespace(redis_matching_seconds=120), prepared, [row, dict(row)],
    )

    assert result == [row, row]
    assert calls == []


def _async_value(value):
    async def return_value(*_args, **_kwargs):
        return value
    return return_value
