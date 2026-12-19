"""The AI only describes what was recorded: sentences the facts deny are dropped, actions are never kept."""
import json

import pytest

from app.core.errors import ExecutionError
from app.features.engagement.member_assessment import MemberAssessmentOutputValidator, RESPONSE_SCHEMA, contradicts
from training.flag.flag_dataset import generate


def facts(events=(0, 3, True), community=(2, 3, True), posts=(1, True), links=(0, True), **values):
    return {'financial_read': False, 'active_sell_posts': 2, 'already_renewed': False,
            'membership_ends_at': '2027-01-20T17:00:00+00:00',
            'model_classification': {'result': 'NEEDS_ATTENTION', 'reasons': ['Tham dự 0/3 sự kiện.'], 'evaluated_at': '2026-12-18T00:00:00Z'},
            'activities': [
                {'code': 'EVENTS_ATTENDED', 'count': events[0], 'opportunities': events[1], 'available': events[2]},
                {'code': 'COMMUNITY_PARTICIPATIONS', 'count': community[0], 'opportunities': community[1], 'available': community[2]},
                {'code': 'B2B_POSTS_PUBLISHED', 'count': posts[0], 'opportunities': None, 'available': posts[1]},
                {'code': 'B2B_CONNECTIONS_MADE', 'count': links[0], 'opportunities': None, 'available': links[1]}]} | values


@pytest.mark.parametrize('statement', [
    'Hội viên đã tham dự 3 sự kiện trong kỳ.',
    'Doanh nghiệp chưa tham gia khảo sát nào trong kỳ.',
    'Doanh nghiệp tham gia 3 trên 3 khảo sát/bình chọn được mở trong kỳ.',
    'Chưa ghi nhận bài giao thương mới của doanh nghiệp trong kỳ.',
    'Có 3 đối tác mới chấp nhận kết nối với doanh nghiệp trong kỳ.',
    'Hội viên đã được ghi nhận gia hạn kỳ tiếp theo.',
    'Kỳ hội viên hiện tại kết thúc ngày 18/12/2026.',
    'Hội viên đang được mô hình xếp vào nhóm bình thường.',
])
def test_a_sentence_the_facts_deny_is_a_contradiction(statement):
    assert contradicts(statement, facts())


@pytest.mark.parametrize('statement', [
    'Trong kỳ có 3 sự kiện mở cho hội viên, doanh nghiệp chưa tham dự sự kiện nào.',
    'Doanh nghiệp tham gia 2 trên 3 khảo sát/bình chọn được mở trong kỳ.',
    'Trong kỳ ghi nhận 1 bài giao thương của hội viên.',
    'Doanh nghiệp đang có 2 bài bán còn hiệu lực.',
    'Chưa có đối tác mới chấp nhận kết nối với doanh nghiệp trong kỳ.',
    'Kỳ hội viên kết thúc ngày 21/01/2027, hội viên chưa gia hạn.',
    'Kỳ hội viên kết thúc ngày 20/01/2027.',
    'Hội viên đang được mô hình xếp vào nhóm cần quan tâm, lý do chính: tham dự 0/3 sự kiện.',
])
def test_a_sentence_the_facts_support_is_kept(statement):
    assert not contradicts(statement, facts())


def test_not_offered_is_not_the_same_as_not_taking_part():
    nothing_offered = facts(events=(0, 0, False))
    assert contradicts('Hội viên chưa tham dự sự kiện nào trong kỳ.', nothing_offered)
    assert not contradicts('Mục sự kiện không áp dụng cho hội viên trong kỳ hoặc chưa đủ dữ liệu.', nothing_offered)


def test_only_the_wrong_sentence_is_dropped():
    validator = MemberAssessmentOutputValidator(facts(), 3000)
    right, wrong = 'Trong kỳ ghi nhận 1 bài giao thương của hội viên.', 'Hội viên đã tham dự 3 sự kiện trong kỳ.'

    assert json.loads(validator.validate(json.dumps({'observations': [wrong, right]}))) == {'observations': [right]}
    with pytest.raises(ExecutionError):
        validator.validate(json.dumps({'observations': [wrong]}))


def test_the_model_is_asked_for_observations_only():
    assert set(RESPONSE_SCHEMA['properties']) == set(RESPONSE_SCHEMA['required']) == {'observations'}


def test_no_correct_sentence_of_the_training_answers_is_taken_for_a_contradiction():
    rows, _ = generate(1500, seed=5)
    flagged = [(item, row['facts']['activities']) for row in rows
               for item in json.loads(row['messages'][-1]['content'])['observations'] if contradicts(item, row['facts'])]
    assert flagged == []
