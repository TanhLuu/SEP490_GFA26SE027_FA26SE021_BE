from types import SimpleNamespace

import pytest

from app.features.assistant.requested_fact import missing_fact, relevant_fact


@pytest.mark.parametrize("question, evidence", [
    ("Ai là người quản lý kho?", "The depot is overseen by Maria."),
    ("Ai quản lý văn phòng?", "Phụ trách văn phòng là Thu."),
    ("Mã số thuế là gì?", "VAT ID: BE 0198"),
    ("Mã thuế là gì?", "Chưa được cấp mã số thuế."),
    ("Ai là giám đốc thư viện?", "Library director: Nina"),
    ("Chi phí sửa chữa bao nhiêu euro?", "Le coût est de 500 euros."),
    ("Đơn giá bao nhiêu?", "Precio: 99 €"),
    ("Số điện thoại hỗ trợ là gì?", "Hotline: 1900 8888"),
    ("Thời hạn bảo hành bao lâu?", "No warranty applies."),
])
def test_shared_place_and_unlabelled_numbers_are_not_proof(question, evidence):
    row = "Cột A: An Bình-05 | Cột B: 305 | Cột C: 445"
    hits = [SimpleNamespace(content=row)]
    assert missing_fact(question, hits)
    assert not relevant_fact(question, [row])
    hits.append(SimpleNamespace(content=evidence))
    assert not missing_fact(question, hits)
    assert relevant_fact(question, [evidence])


def test_do_not_short_circuit_other_scripts_or_composite_questions():
    assert not missing_fact("Đơn giá bao nhiêu?", [SimpleNamespace(content="価格は五百円")])
    assert not missing_fact("So sánh chi phí và thời hạn", [])
