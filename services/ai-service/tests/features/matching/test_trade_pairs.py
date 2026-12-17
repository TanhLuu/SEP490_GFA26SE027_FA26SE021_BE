import pytest

from app.features.matching.product_relevance import equipment_mismatch, trade_pair, trade_text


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
