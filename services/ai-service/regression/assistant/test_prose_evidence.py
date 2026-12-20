from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4
import json
import pytest

from app.core.errors import ExecutionError
from app.features.assistant.claim_review import check_claims
from app.features.assistant import prose_evidence as prose
from app.features.assistant.prose_evidence import aligned, prose_candidates, semantic_matches, translation_values


def test_neighbouring_exception_and_condition_are_one_verbatim_quote():
    rule = 'If the permit is valid, access is granted.\nOtherwise the entrance remains closed.'
    hit = SimpleNamespace(content=rule)
    assert [(q.quote, t) for q, t in prose_candidates([hit])] == [(rule, rule)]


def test_never_attach_an_exception_from_a_different_hit():
    hits = [SimpleNamespace(content=line) for line in (
        'All members are eligible for early access.', 'Except when otherwise stated in the application.'
    )]
    assert not prose_candidates(hits)


@pytest.mark.parametrize(('original', 'incomplete'), [
    ('If approved, send notice. Otherwise wait.', 'Nếu được duyệt, gửi thông báo.'),
    ('Members are exempt.', 'Hội viên cần nộp phí.'),
    ('The tariff expired.', 'Bảng giá hiện hành.'),
    ('Since 2010, badges are mandatory.', 'Sau năm 2010, thẻ là bắt buộc.'),
    ('After 08/12/2034 we move.', 'Từ ngày 08/12/2034 chúng tôi di chuyển.'),
    ('Her colleague signed.', 'Đồng nghiệp của anh ta đã ký.'),
    ('On Fridays, come to the office.', 'Hãy tới văn phòng vào thứ bảy.'),
    ('The course runs on Monday.', 'Khóa học diễn ra hàng tuần.'),
    ('Local residents are not eligible.', 'Người dân địa phương đủ điều kiện.'),
    ('If the weather permits, walk.', 'Đi bộ.'),
    ('Visitors must not enter.', 'Khách được vào.'),
    ('Send to AB-72 by 23 July 2028.', 'Gửi đến CD-72 chậm nhất ngày 23/07/2028.'),
    ('Open 06:10 to 16:20.', 'Mở từ 16:20 đến 06:10.'),
])
def test_lost_conditions_and_reversed_values_are_not_valid_translations(original, incomplete):
    assert not aligned(original, incomplete)


def test_keep_names_and_weekday_labels_separate():
    text, names = translation_values("On Thursdays, meet Zoë O’Neill at 08:00.")
    assert list(names.values()) == ['Zoë O’Neill']
    assert 'thứ năm' in text
    assert '08:00' in text
    assert all(text.count(marker) == 1 for marker in names)


def test_raw_marker_is_never_treated_as_a_protected_name():
    with pytest.raises(ExecutionError):
        translation_values("Send the key ZX1Z to the desk.")


def test_semantic_match_retains_close_alternatives_and_ignores_distractors():
    pool = ('first', 'exception', 'irrelevant')
    assert semantic_matches(pool, [[1, 0], [1, 0], [1, .1], [0, 1]]) == pool[:2]
    assert not semantic_matches(pool, [[1, 0], [0, 1], [0, 1], [0, 1]])
    assert not semantic_matches(pool, [[1, 0], [1, 0]])


def test_cannot_use_a_standalone_exception_as_a_rule():
    assert not prose_candidates([SimpleNamespace(content='Otherwise everyone will be allowed inside.')])


def test_multiple_consecutive_qualifications_stay_together():
    rule = ('Visitors enter at the gate.\nHowever the gate closes in winter.\n'
            'In that case, contact the office.')
    selected = prose_candidates([SimpleNamespace(content=rule)])
    assert [q.quote for q, _ in selected] == [rule]


def test_a_private_exception_cannot_leave_the_general_rule_on_its_own():
    rule = 'Send all replies to the office.\nUnless directed to contact x@example.org.'
    assert not prose_candidates([SimpleNamespace(content=rule)])


@pytest.mark.asyncio
async def test_verbatim_but_unrelated_prose_still_requires_review():
    execution = SimpleNamespace(execute=AsyncMock(return_value=SimpleNamespace(
        content=json.dumps(dict(meaning='Discount for residents', unsupported_detail='irrelevant', support='NO')))))
    command = SimpleNamespace(tenant_id=uuid4(), correlation_id=str(uuid4()))
    source = SimpleNamespace(quote='Cư dân được giảm phí.')
    answer = json.dumps(dict(sections=[dict(text=source.quote, sources=[1])]))
    with pytest.raises(ExecutionError):
        await check_claims(execution, command, answer, [source], 8192, question='Ai phụ trách kho?')
    execution.execute.assert_awaited_once()


def test_calendar_reference_can_add_a_lower_ranked_exception():
    pool = ((None, 'The fee is normally due.'), (None, 'On Mondays the fee is waived.'))
    vectors = [[1, 0], [1, 0], [.9, .43589]]
    assert semantic_matches(pool, vectors, 'Phí vào thứ hai có gì khác?') == pool
    assert semantic_matches(pool, vectors, 'Lệ phí thông thường?') == pool[:1]


@pytest.mark.asyncio
@pytest.mark.parametrize('uncertain', [False, True])
async def test_fallback_must_pass_the_same_review_and_keep_the_original_quote(monkeypatch, uncertain):
    source = 'If the trail is muddy, the group must wait at the lodge.'
    hit = SimpleNamespace(content=source)
    command = SimpleNamespace(tenant_id=uuid4(), correlation_id=str(uuid4()))
    answer = json.dumps(dict(sections=[dict(text='Nếu đường lầy, cả nhóm phải chờ ở nhà nghỉ.', sources=[1])]))
    embeddings = AsyncMock(return_value=('model', [[1, 0], [1, 0]]))
    monkeypatch.setattr(prose, 'create_embedding_service', lambda *_: SimpleNamespace(embed_with_model=embeddings))
    monkeypatch.setattr(prose, 'context_window', AsyncMock(return_value=8192))
    rejected = ExecutionError(prose.ErrorCode.ASSISTANT_INVALID_RESPONSE)
    review = AsyncMock(side_effect=[rejected, rejected if uncertain else None])
    monkeypatch.setattr(prose, 'check_claims', review)
    execution = SimpleNamespace(database=None, settings=None, execute=AsyncMock(return_value=SimpleNamespace(content=answer)))
    result = await prose.read_prose(execution, command, [hit], 'Đường lầy thì phải làm gì?', 4)
    assert review.await_count == execution.execute.await_count == 2
    assert embeddings.await_count == 1
    if uncertain:
        assert not result
    else:
        assert result[0][0].hit is hit and result[0][0].quote == source


def test_equivalent_boundaries_keep_their_original_meaning():
    assert aligned('Since 2035 we meet at noon.', 'Kể từ năm 2035, chúng tôi gặp lúc 12 giờ trưa.')
    assert aligned('Before 01/04/2031.', 'Trước ngày 01/04/2031.')
