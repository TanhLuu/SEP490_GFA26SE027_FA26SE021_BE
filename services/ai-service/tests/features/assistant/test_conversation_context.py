import json
from types import SimpleNamespace
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.features.advisory.schemas import AssistantRequest
from app.features.assistant.assistant_evidence import needs_previous_context
from app.features.assistant.assistant_turn import planning_command
from app.features.assistant.intent_router import document_aspect_follow_up
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.long_document_evidence import explicit_package_deadline, named_package_quotes
from app.features.execution.runtime_settings import pin_settings


@pytest.mark.parametrize(('message', 'use_history', 'same_subject'), [
    ('Vậy hạn đóng là khi nào?', True, True),
    ('Vậy cần nộp những gì?', True, True),
    ('Đóng qua đâu?', True, True),
    ('Hạn thanh toán là ngày nào?', True, True),
    ('han dong cua goi do la khi nao', True, True),
    ('Còn hạng Bạc thì sao?', True, False),
    ('Còn chương trình Cầu nối xanh tổ chức ở đâu?', False, False),
    ('Thế thì hạng Bạc đóng khi nào?', False, False),
    ('Hạn đóng của gói Đỏ là khi nào?', False, False),
])
def test_follow_up_context_distinguishes_aspects_from_new_subjects(message, use_history, same_subject):
    assert needs_previous_context(message) is use_history
    assert needs_previous_context(message, same_subject_only=True) is same_subject


def prior_turn(question, answer, document_id=None):
    execution_id = uuid4()
    citations = [{'external_document_id': document_id, 'excerpt': answer}] if document_id else []
    return (
        SimpleNamespace(role='ASSISTANT', content=answer, citations=citations,
                        execution_id=execution_id, turn_kind='documents-multi-v1'),
        SimpleNamespace(role='USER', content=question, citations=[],
                        execution_id=execution_id, turn_kind='documents-multi-v1'),
    )


def plan_state(question, history):
    request = AssistantRequest(tenant_id=uuid4(), correlation_id='history-test',
        user_message=question, retrieval_query=question,
        source_types=['ASSOCIATION_DOCUMENT'], association_document_ids=[])
    settings = pin_settings(Settings())
    _, _, _, state = planning_command(request, question, settings, history)
    return json.loads(state)['state']


def test_short_sourced_reply_retains_a_document_reference():
    document = str(uuid4())
    previous = 'Hội phí hạng Vàng là bao nhiêu?'
    history = prior_turn(previous, 'Hội phí hạng Vàng là 2000000 VND.', document)

    state = plan_state('Vậy hạn đóng là khi nào?', history)

    assert state['recent_user_requests'] == [previous]
    assert state['grounded_reference']['document_ids'] == [document]


def test_only_three_recent_turns_can_help_resolve_a_follow_up():
    history = tuple(row for index in range(5) for row in prior_turn(
        f'Vậy điều kiện thứ {index} là gì?', 'Tài liệu chưa cung cấp thông tin để trả lời câu hỏi này.'))
    question = 'Vậy cần nộp những gì?'
    request = AssistantRequest(tenant_id=uuid4(), correlation_id='bounded-history',
        user_message=question, retrieval_query=question,
        source_types=['ASSOCIATION_DOCUMENT'], association_document_ids=[])
    _, count, selected, state = planning_command(request, question, pin_settings(Settings()), history)
    assert count <= 6 and sum(len(message.content) for message in selected) <= 2000
    assert 'điều kiện thứ 3' not in state and 'điều kiện thứ 4' not in state
    assert len(history) == 10  # The stored conversation is never pruned by prompt compaction.


def test_new_subject_can_inherit_question_aspect_without_the_old_document():
    previous = 'Hội phí hạng Vàng là bao nhiêu?'
    history = prior_turn(previous, 'Hội phí hạng Vàng là 2000000 VND.', str(uuid4()))

    state = plan_state('Còn hạng Bạc thì sao?', history)

    assert state['recent_user_requests'] == [previous]
    assert 'grounded_reference' not in state


@pytest.mark.parametrize('new_topic_has_evidence', [True, False])
def test_follow_up_only_uses_the_latest_standalone_topic(new_topic_has_evidence):
    document = str(uuid4())
    latest = 'Hội phí hạng Bạc là bao nhiêu?'
    history = (
        *prior_turn(latest, 'Hội phí hạng Bạc là 3000000 VND.' if new_topic_has_evidence
                    else 'Chưa tìm thấy thông tin phù hợp.', document if new_topic_has_evidence else None),
        *prior_turn('Hội phí hạng Vàng là bao nhiêu?', 'Hội phí hạng Vàng là 2000000 VND.', document),
    )

    state = plan_state('Vậy hạn đóng là khi nào?', history)

    assert state['recent_user_requests'] == [latest]
    if new_topic_has_evidence:
        assert 'hạng Bạc' in state['grounded_reference']['reply']
    else:
        assert 'grounded_reference' not in state


@pytest.mark.parametrize(('question', 'available', 'use_documents'), [
    ('Hạn thanh toán là ngày nào?', ['silver'], True),
    ('Hạn thanh toán là ngày nào?', ['gold'], False),
    ('Hạn thanh toán của tôi là ngày nào?', ['silver'], False),
    ('Còn hạn không?', ['silver'], False),
    ('Còn chương trình Cầu nối xanh tổ chức ở đâu?', ['silver'], False),
])
def test_subjectless_policy_routing_requires_a_current_source(question, available, use_documents):
    state = json.dumps({'current_message': question, 'state': {
        'grounded_reference': {'document_ids': ['silver']},
        'documents': [{'document_id': identity} for identity in available],
    }})
    assert document_aspect_follow_up(state) is use_documents


@pytest.mark.parametrize(('question', 'previous', 'expected'), [
    ('Vậy hạn đóng là khi nào?', 'Hội phí hạng Vàng là bao nhiêu?', 'Hạn đóng là ngày 12/12/2026.'),
    ('Hội phí hạng Bạc là bao nhiêu?', 'Hội phí hạng Vàng là bao nhiêu?', 'Hạn đóng là ngày 25/12/2026.'),
])
def test_follow_up_in_one_document_preserves_only_the_named_package_and_common_rule(question, previous, expected):
    shared = 'Quy định chung áp dụng cho mọi hội viên.'
    gold = 'Hạng Vàng có hội phí 2000000 VND. Hạn đóng là ngày 12/12/2026.'
    silver = 'Hạng Bạc có hội phí 3000000 VND. Hạn đóng là ngày 25/12/2026.'
    hit = SimpleNamespace(content=f'{shared}\n{gold}\n{silver}')

    quotes = named_package_quotes(hit, question, previous)

    assert [quote.quote for quote in quotes] == [shared, gold if expected in gold else silver]
    assert all(quote.hit is hit for quote in quotes)


@pytest.mark.parametrize(('source', 'verified'), [
    ('Hạn đóng hội phí hạng Bạc là ngày 25/12/2026.', True),
    ('Hạn đóng hội phí hạng Bạc là ngày 30/02/2026.', False),
    ('Hạn đóng hội phí hạng Vàng là ngày 12/12/2026.', False),
    ('Hạn đóng hội phí hạng Bạc là ngày 25/12/2026. Nếu gia hạn thì hạn khác là 28/12/2026.', False),
])
def test_deadline_when_model_misses_evidence_requires_one_valid_literal_date(source, verified):
    proof = EvidenceQuote(SimpleNamespace(), source)
    result = explicit_package_deadline('Hạn thanh toán là ngày nào?',
                                       'Hội phí hạng Bạc là bao nhiêu?', (proof,))
    assert result is (proof if verified else None)
