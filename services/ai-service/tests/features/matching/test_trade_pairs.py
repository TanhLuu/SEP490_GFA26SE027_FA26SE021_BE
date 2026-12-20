import pytest
from contextlib import nullcontext
from types import SimpleNamespace
from uuid import uuid4

from app.core.errors import ErrorCode, ExecutionError
from app.features.matching import product_relevance
from app.features.matching.product_relevance import (
    ProductFitValidator, category_compatible, equipment_mismatch, product_evidence, rule_verdict,
    accessory_mismatch, title_codes, title_words, titles_related, trade_pair, trade_text,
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


def test_categories_of_another_group_are_rejected_and_neighbours_admitted():
    request = SimpleNamespace(category_code='BOX', parent_category_code='PACKAGING')

    assert category_compatible(request, 'BOX', 'PACKAGING')
    assert category_compatible(request, 'FILM', 'PACKAGING')  # a neighbouring category: titles are checked next
    assert not category_compatible(request, 'TRUCKING', 'LOGISTICS')
    assert category_compatible(request, None, 'PACKAGING')
    assert not category_compatible(SimpleNamespace(category_code='BOX', parent_category_code=None), 'FILM', 'PACKAGING')


@pytest.mark.parametrize(('buy', 'sell', 'verdict'), [
    ('Cần mua giấy kraft cuộn 150gsm', 'Giấy kraft cuộn 150gsm', None),
    ('Cần mua giấy kraft cuộn 150gsm', 'Giay kraft cuon', None),  # unaccented still names the item
    ('Cần mua giấy kraft cuộn 150gsm', 'Thùng carton 5 lớp', 'category'),
    ('Cần mua giấy kraft cuộn', 'Kraft paper roll', 'category'),  # another category needs the item in the title
])
def test_a_neighbouring_category_must_name_the_same_item(buy, sell, verdict):
    assert rule_verdict(buy, sell, other_category=True) == verdict


@pytest.mark.parametrize('content', [
    '{"compatible": [true]}',
    '{"fit": "SAME"}',
    '{"buy_item": "giấy", "sell_item": "giấy", "fit": "YES"}',
    '{"buy_item": "giấy", "sell_item": 1, "fit": "SAME"}',
    '{"buy_item": "giấy", "sell_item": "giấy", "fit": "SAME", "reason": "same industry"}',
    '{"buy_item": "%s", "sell_item": "giấy", "fit": "SAME"}' % ('x' * 121),
])
def test_product_fit_contract_rejects_untrusted_or_unknown_answers(content):
    with pytest.raises(ExecutionError) as error:
        ProductFitValidator().validate(content)
    assert error.value.code == ErrorCode.INVALID_RESPONSE


def test_product_fit_contract_accepts_both_items_and_a_known_verdict():
    content = '{"buy_item": "hạt nhựa PP", "sell_item": "hạt nhựa PP", "fit": "PARTIAL"}'
    assert ProductFitValidator().validate(content) == '{"buy_item":"hạt nhựa PP","sell_item":"hạt nhựa PP","fit":"PARTIAL"}'


@pytest.mark.parametrize(('buy', 'sell', 'related'), [
    ('Cần mua giấy kraft cuộn 150gsm', 'Cuộn giấy Kraft nâu 150 g/m2', True),
    ('Hạt nhựa PP nguyên sinh', 'Thu mua hạt PP homo làm khay', True),  # "hạt … PP", one word apart
    ('Thuê dịch vụ kế toán thuế trọn gói', 'Nhận làm kế toán thuế cho doanh nghiệp', True),
    ('Cần mua gạo', 'Gạo ST25 túi 5 kg', True),  # a one-word item inside the other title
    ('Cần mua giấy kraft cuộn 150gsm', 'Giấy couche 150gsm', False),
    ('Cần mua giấy kraft cuộn', 'Giấy kraft cuộn 80gsm', True),
    ('Cần mua giấy kraft cuộn 150gsm', 'Thép tấm cán nóng', False),
    ('Mua gạo tấm', 'Gạo ST25 túi 5 kg', False),
    ('Thuê dịch vụ kế toán thuế', 'Dịch vụ thuê xe tải', False),  # "thuê" is filler, "thuế" is not
    ('Cần mua giấy kraft cuộn', 'Kraft paper roll 150gsm', True),  # English: left to the model
    ('Cần mua giấy kraft cuộn', 'Giay kraft cuon', True),  # unaccented: left to the model
])
def test_unrelated_vietnamese_titles_are_rejected_before_the_model(buy, sell, related):
    assert titles_related(buy, sell) is related


@pytest.mark.parametrize(('buy', 'sell', 'related'), [
    # Before: words with digits were dropped, so "ST25" and "LBP2900" never counted and these were rejected.
    ('Cần mua gạo ST25 đóng túi 5 kg', 'Gạo thơm ST25 Sóc Trăng', True),
    ('Cần mua cáp điện CVV 3x2,5', 'Dây CVV 3 lõi 2,5mm2', True),
    ('Cần mua máy in Canon LBP2900', 'Canon LBP2900 chính hãng', True),
    ('cần mua gạo st25 đóng túi', 'Gạo thơm ST25 Sóc Trăng', True),  # a code written in lower case
    ('Cần mua cáp CVV 3x2,5', 'Cáp CXV 3x2,5', False),  # different codes share nothing else
    ('Cần mua giấy kraft cuộn 150gsm', 'Giấy couche 150gsm', False),  # a measure is not a code
])
def test_titles_sharing_a_product_code_go_to_the_model(buy, sell, related):
    assert titles_related(buy, sell) is related


@pytest.mark.parametrize(('title', 'codes'), [
    ('Thép thanh vằn D16 CB400', {'d16', 'cb400'}),
    ('cần mua gạo st25', {'st25'}),
    ('Hạt nhựa PP giao HCM xuất VAT', {'pp'}),  # places and invoices are not codes
    ('Cáp CVV 2,5 mm2 cuộn 100 m', {'cvv'}),  # units are not codes
    ('Giấy kraft 150gsm, 5kg, khổ 1m6', set()),  # measures start with a digit
    ('CẦN MUA GIẤY KRAFT', set()),  # an upper-case title is not a list of abbreviations
])
def test_product_codes_of_a_title(title, codes):
    assert title_codes(title) == codes


def test_rule_verdict_names_the_rule():
    assert rule_verdict('Máy đóng hộp', 'Hộp giấy') == 'equipment'
    assert rule_verdict('Cần mua giấy kraft cuộn', 'Thép tấm cán nóng') == 'title'
    assert rule_verdict('Cần mua giấy kraft cuộn', 'Giấy kraft cuộn 80gsm') is None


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
            return SimpleNamespace(content='{"buy_item":"thùng carton","sell_item":"thùng carton","fit":"SAME"}')

    monkeypatch.setattr('app.features.execution.service.create_execution_service', lambda *_: Execution())
    monkeypatch.setattr('app.providers.capacity.admitted', lambda *_args, **_kwargs: nullcontext())
    prepared, row = _matching_request()

    result = await product_relevance.compatible_rows(
        SimpleNamespace(redis_cache=None), SimpleNamespace(redis_matching_seconds=0), prepared, [row, dict(row)],
    )

    assert len(calls) == 1
    assert result == [row, row]


@pytest.mark.asyncio
@pytest.mark.parametrize(('fit', 'scores'), [('SAME', [0.8]), ('PARTIAL', [0.8]), ('DIFFERENT', [])])
async def test_close_variants_are_kept_and_different_products_are_dropped(monkeypatch, fit, scores):
    class Execution:
        async def execute(self, *args, **kwargs):
            return SimpleNamespace(content='{"buy_item":"a","sell_item":"b","fit":"%s"}' % fit)

    monkeypatch.setattr('app.features.execution.service.create_execution_service', lambda *_: Execution())
    monkeypatch.setattr('app.providers.capacity.admitted', lambda *_args, **_kwargs: nullcontext())
    prepared, row = _matching_request()

    result = await product_relevance.compatible_rows(
        SimpleNamespace(redis_cache=None), SimpleNamespace(redis_matching_seconds=0), prepared, [{**row, 'score': 0.8}],
    )

    assert [item['score'] for item in result] == scores


@pytest.mark.asyncio
async def test_unrelated_titles_never_reach_the_model(monkeypatch):
    class Execution:
        async def execute(self, *args, **kwargs):
            raise AssertionError('a title-rule rejection must not call the model')

    monkeypatch.setattr('app.features.execution.service.create_execution_service', lambda *_: Execution())
    prepared, row = _matching_request()
    row = {**row, 'product_content': 'SELL: Thép tấm cán nóng\nQuy cách sản phẩm: dày 5 mm'}

    assert await product_relevance.compatible_rows(
        SimpleNamespace(redis_cache=None), SimpleNamespace(redis_matching_seconds=0), prepared, [row]) == []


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
            assert identity['kind'] == 'product-fit-decision-v2'
            return identity['pair_sha256']

        async def get(self, ticket):
            return 'SAME'

        async def put(self, *args):
            raise AssertionError('a cache hit must not be rewritten')

    class Execution:
        async def execute(self, *args, **kwargs):
            calls.append(1)
            return SimpleNamespace(content='{"buy_item":"a","sell_item":"b","fit":"DIFFERENT"}')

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


@pytest.mark.parametrize(('text', 'masked'), [
    ('Định lượng 120-200gsm, khổ 1,2-1,6 m, độ ẩm 6-8%', 'Định lượng #gsm, khổ # m, độ ẩm #%'),
    ('Kích thước 25x30 cm, 12 tháng', 'Kích thước # cm, # tháng'),
    ('Gạo ST25 túi 5 kg', 'Gạo ST25 túi # kg'),  # product codes stay
    ('Hạt PP 1102K, model 2024', 'Hạt PP 1102K, model 2024'),
])
def test_measured_amounts_are_hidden_from_the_model_but_codes_stay(text, masked):
    assert product_relevance.mask_amounts(text) == masked


def test_the_model_sees_masked_amounts():
    request = product_relevance.product_fit_request('Giấy kraft cuộn 150gsm', 'Giấy kraft cuộn 80gsm')
    assert '"BUY": "Giấy kraft cuộn #gsm"' in request[-1].content and '80' not in request[-1].content


def test_strong_matches_keep_their_order_instead_of_tying_at_one():
    from app.features.matching.matching_service import category_score
    request = SimpleNamespace(category_code='PAPER', parent_category_code='PACKAGING')

    best, good = category_score(0.98, request, 'PAPER', 'PACKAGING'), category_score(0.92, request, 'PAPER', 'PACKAGING')

    assert 0 < good < best <= 1


@pytest.mark.parametrize(('combined', 'category', 'kept'), [
    (0.40, 'PAPER', True), (0.39, 'PAPER', False),  # 0.40 + 0.15 bonus reaches 0.55
    (0.55, None, True), (0.54, None, False),
])
def test_the_configured_minimum_keeps_its_meaning(combined, category, kept):
    from app.features.matching.matching_service import category_score, meets_minimum
    request = SimpleNamespace(category_code='PAPER', parent_category_code='PACKAGING')

    assert meets_minimum(category_score(combined, request, category, None), 0.55) is kept


@pytest.mark.parametrize(('buy', 'sell'), [
    # Before: no shared word pair, so these correct offers were rejected before the model.
    ('Thuê sửa chữa máy lạnh văn phòng', 'Sửa điều hòa tận nơi'),
    ('Cần thuê xe nâng điện 2 tấn', 'Thuê forklift 2 tấn theo tháng'),
    ('Thuê vận chuyển container 40 feet Cát Lái - Bình Dương', 'Dịch vụ trucking container nội địa'),
    ('Cần mua chuột máy tính không dây', 'Chuột ko dây giá sỉ'),
])
def test_synonyms_are_written_one_way_before_titles_are_compared(buy, sell):
    assert titles_related(buy, sell)


def test_a_synonym_phrase_becomes_one_spelling():
    assert title_words('Sửa điều hòa tận nơi') == ['sua', 'may', 'lanh', 'tan', 'noi']


@pytest.mark.parametrize(('buy', 'sell', 'accessory'), [
    ('Cần mua chuột máy tính không dây', 'Pin AA cho chuột không dây', True),
    ('Cần mua gạo ST25 đóng túi 5 kg', 'Bao PP dệt đựng gạo 25 kg', True),
    ('Cần mua cà phê hạt Robusta rang mộc', 'Túi zip đựng cà phê có van một chiều', True),
    ('Cần mua thép cuộn cán nóng', 'Sơn chống gỉ cho thép', True),
    ('Cần mua gạo tấm thơm', 'Gạo tấm thơm cho bếp ăn công nghiệp', False),  # the part names the item
    ('Thuê dịch vụ kế toán thuế trọn gói', 'Nhận làm kế toán thuế cho doanh nghiệp nhỏ', False),
    ('Cần mua cục sạc điện thoại', 'Sạc nhanh cho điện thoại Samsung', False),  # may be the charger: left to the model
    ('Cần mua pin cho chuột không dây', 'Pin AA cho chuột không dây', False),  # both are accessories: parts compared
    ('Cần mua thùng carton 5 lớp', 'Thùng carton đựng hàng xuất khẩu', False),
])
def test_something_made_for_the_item_is_not_the_item(buy, sell, accessory):
    assert accessory_mismatch(buy, sell) is accessory
    assert (rule_verdict(buy, sell) == 'accessory') is accessory
