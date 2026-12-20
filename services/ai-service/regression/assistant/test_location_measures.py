import asyncio
from types import SimpleNamespace

import pytest

from app.core.vietnamese_policy import is_vietnamese_prose
from app.features.assistant import location_measures as lm
from app.features.assistant.requested_fact import missing_fact


def hit(text):
    return SimpleNamespace(content=text, document_id=1, source_version='2', content_sha256=text)


def test_location_and_technical_terms_do_not_allow_foreign_prose():
    assert is_vietnamese_prose('Tại Coimbra có bao nhiêu container?')
    assert is_vietnamese_prose('Ngân sách của cơ sở Vienna là bao nhiêu euro?')
    assert not is_vietnamese_prose('Tại Vienna please explain this policy')


def test_budget_is_not_answered_by_a_place_name_or_table_index():
    q = 'Kinh phí tại Lâm Đồng là bao nhiêu?'
    assert missing_fact(q, [hit('Tại Lâm Đồng, mất 15 phút.')])
    assert not missing_fact(q, [hit('Tại Lâm Đồng, kinh phí là 100 đồng.')])


def test_distinct_locations_and_units():
    q = 'So sánh thời gian di chuyển tại Paris với thời hạn bảo hành ở Hải Dương?'
    assert lm.comparison(q) == (('thời gian di chuyển', 'Paris'), ('thời hạn bảo hành', 'Hải Dương'))
    assert not lm.comparison('So sánh hai điều khoản.')
    rows = list(lm.measures([hit('At Paris, the trip takes 18 minutes. Check-in takes 10 minutes.')], 'Paris'))
    assert rows[0].value == '18 phút'


@pytest.mark.parametrize('text', [
    'Tại Huế, mất từ 3 đến 5 ngày.',
    'Tại Huế, phải chờ ít nhất 2 giờ.',
    'At Huế, it takes 3 days unless otherwise agreed.',
    'At Huế, delivery requires 3.5 hours.',
    'At Huế, delivery takes -5 hours.',
    'At London, the trip takes 10 minutes.',
])
def test_never_simplify_qualified_values(text):
    assert not list(lm.measures([hit(text)], 'Huế'))


@pytest.mark.asyncio
async def test_only_batch_identical_authorized_scope(monkeypatch):
    calls = []
    db = SimpleNamespace(pending_measure_batches={})

    async def embed(tenant, texts):
        calls.append((tenant, texts))
        return None, [[i] for i in range(len(texts))]

    monkeypatch.setattr(lm, 'create_embedding_service', lambda *_: SimpleNamespace(embed_with_model=embed))
    await asyncio.gather(*(lm._vectors(db, None, tenant, [hit(doc)], [label])
                           for tenant, doc, label in [(1,'a','x'), (1,'a','y'), (2,'a','z'), (1,'b','w')]))
    assert len(calls) == 3 and (1, ['x','y']) in calls
    assert not db.pending_measure_batches
