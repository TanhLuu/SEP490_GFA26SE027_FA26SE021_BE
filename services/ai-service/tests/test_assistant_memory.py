from usage_policy_helpers import policy
"""Conversation intent, private context and conservative durable reuse regressions."""
from types import SimpleNamespace
from uuid import uuid4

import pytest

from usage_policy_helpers import PolicySettings as Settings
from app.schemas.usage_policy import UsageConfiguration
from app.services.assistant_cache import AssistantAnswerCache, CachedAnswer, source_backed_answer
from app.services.assistant_dialogue import bounded_history, canonical_question, dialogue_command, dialogue_route, rewrite_request
from app.services.assistant_evidence import contextual_message, followup_query, independent_question


@pytest.mark.parametrize('text', ['Cảm ơn', 'cảm ơn bạn!', 'cam on ban', 'Xin chào 👋', 'Tạm biệt', 'ok',
    'Cảm ơn bạn rất nhiều nhé', 'Cám ơn bạn nhiều lắm', 'Ok cảm ơn nha', 'Xin chào bạn', '👍'])
def test_social_turns_skip_documents(text):
    assert dialogue_route(text) == 'SOCIAL'
    assert not independent_question(text)


@pytest.mark.parametrize('text', ['Cảm ơn, nhưng hạn nộp?', 'Chào bạn, phí sự kiện là bao nhiêu?',
    'Cảm ơn bạn đã cho biết mức phí, còn gia hạn thì sao?', 'Chào mừng hội viên quy định như nào?'])
def test_mixed_social_and_domain_questions_are_never_swallowed(text):
    assert dialogue_route(text) == 'QUESTION'


def test_acknowledgement_does_not_silently_choose_a_fee_or_trigger_rag():
    assert dialogue_route('được rồi', [SimpleNamespace(role='ASSISTANT', content='Bạn muốn hỏi phí gói nào?')]) == 'CLARIFY'
    assert dialogue_route('cảm ơn', [SimpleNamespace(role='ASSISTANT', content='Bạn muốn hỏi phí gói nào?')]) == 'SOCIAL'


@pytest.mark.parametrize('message', ['không', 'không cần', 'không, cảm ơn', 'chưa cần', 'thôi không cần'])
def test_declining_more_help_after_farewell_closes_without_rag(message):
    rows = [SimpleNamespace(role='ASSISTANT', content='Tạm biệt, có cần giúp gì khác không?', citations=[]),
        SimpleNamespace(role='USER', content='tạm biệt')]
    assert dialogue_route(message, rows) == 'CLOSE'
    assert not independent_question(message)


@pytest.mark.parametrize('message', ['không', 'có', 'chưa', 'không đúng', 'sai rồi'])
def test_short_domain_reply_keeps_subject_instead_of_searching_a_single_word(message):
    rows = history('Thủ tục gia nhập hiệp hội năm 2034?')
    rows[0].citations = [{'external_document_id': 'document'}]
    assert dialogue_route(message, rows) == 'QUESTION'
    assert 'Thủ tục gia nhập hiệp hội năm 2034' in followup_query(message, rows)
    assert not independent_question(message)


def test_standalone_negative_clarifies_and_negative_domain_question_is_not_swallowed():
    assert dialogue_route('không') == 'CLARIFY'
    assert dialogue_route('Không cần đặt cọc đúng không?') == 'QUESTION'
    assert dialogue_route('Không, phí sự kiện thì sao?') == 'QUESTION'


def test_short_reply_receives_the_actual_previous_social_exchange():
    rows = history('tạm biệt')
    rows[0].content = 'Tạm biệt, có cần giúp gì khác không?'
    request = SimpleNamespace(tenant_id=uuid4(), correlation_id='test', idempotency_key=None)
    command, _ = dialogue_command(request, 'không', Settings(_env_file=None), route='CLOSE', history=rows)
    assert [message.role for message in command.messages] == ['system', 'user', 'assistant', 'user']
    assert command.messages[-2].content == rows[0].content
    assert command.messages[-1].content == 'không'


def test_existing_thread_with_old_unrequested_fee_reply_can_still_close():
    rows = history('tạm biệt', 'không')
    rows[0].content = 'Phí sự kiện là 350.000 đồng.'
    rows[0].citations = [{'external_document_id': 'document'}]
    assert dialogue_route('không', rows) == 'CLOSE'


@pytest.mark.parametrize('message', ['Tôi chưa hiểu', 'Là sao?', 'Hạn nộp?', 'Giải thích dễ hiểu hơn'])
def test_social_history_alone_is_never_treated_as_a_domain_subject(message):
    assert dialogue_route(message, history('Xin chào', 'Tạm biệt')) == 'CLARIFY'


@pytest.mark.parametrize('disabled', ['memory', 'source'])
def test_dialogue_never_sends_disabled_memory_or_old_sourced_facts(disabled):
    rows = history('Tệp chứa thông tin riêng')
    rows[0].content = 'PRIVATE-FACT-9278'
    settings = Settings(_env_file=None)
    if disabled == 'memory':
        settings = settings.model_copy(update={'assistant_history_max_chars': 0})
    else:
        rows[0].citations = [{'external_document_id': 'document'}]
    request = SimpleNamespace(tenant_id=uuid4(), correlation_id='test', idempotency_key=None)
    command, _ = dialogue_command(request, 'không', settings, route='CLOSE', history=rows)
    assert len(command.messages) == 2 and all('PRIVATE-FACT' not in message.content for message in command.messages)


def test_short_unnamed_question_requests_clarification_only_without_context():
    assert dialogue_route('Hạn nộp?') == 'CLARIFY'
    assert dialogue_route('Hạn nộp?', [SimpleNamespace(role='USER', content='Hội phí năm 2034?')]) == 'QUESTION'


def history(*questions):
    result = []
    for question in questions:
        identity = uuid4()
        result[0:0] = [SimpleNamespace(role='ASSISTANT', content='Câu trả lời trước.', execution_id=identity),
            SimpleNamespace(role='USER', content=question, execution_id=identity)]
    return result


def test_topic_survives_social_interludes_and_multiple_short_followups():
    rows = history('Hội phí năm 2034 là bao nhiêu?', 'Cảm ơn bạn', 'Hạn nộp?', 'Cảm ơn')
    query = followup_query('Còn gia hạn?', rows)
    assert 'Hội phí năm 2034' in query and 'Hạn nộp?' in query
    assert 'Cảm ơn' not in query and 'Câu trả lời trước.' not in query
    assert 'Hội phí năm 2034' in followup_query('Cảm ơn, nhưng hạn nộp?', rows)
    assert followup_query('Phí sự kiện thường niên?', rows) == 'Phí sự kiện thường niên?'


def test_zero_memory_suppresses_history_and_subject_hints():
    rows = bounded_history(history('Thông tin riêng PRIVATE-MARKER'), 0)
    assert rows == []
    assert followup_query('Hạn nộp?', rows) == 'Hạn nộp?'
    assert contextual_message('Còn gia hạn?', rows) == 'Còn gia hạn?'


def test_history_uses_complete_recent_pairs_only():
    rows = history('Chủ đề cũ', 'Chủ đề mới')
    assert bounded_history(rows, 40) == rows[:2]
    assert bounded_history(rows, 1) == []


def test_polite_public_question_is_shareable_but_personal_question_is_not():
    assert independent_question('Cho tôi hỏi: Hội phí năm 2034 là bao nhiêu?')
    assert not independent_question('Cho tôi hỏi: Công ty tôi đã nộp hội phí chưa?')
    assert not independent_question('Cho tôi hỏi: Hồ sơ của user@example.com được duyệt chưa?')


def test_canonical_question_only_removes_politeness_not_conditions():
    assert canonical_question('Cho tôi hỏi: Hội phí năm 2034 là bao nhiêu?') == canonical_question('Hội phí năm 2034 là bao nhiêu')
    questions = ['Hội phí năm 2034 là bao nhiêu?', 'Hội phí năm 2035 là bao nhiêu?',
        'Phí sự kiện năm 2034 là bao nhiêu?', 'Hội phí theo tháng là bao nhiêu?',
        'Được gia hạn trước ngày 20?', 'Không được gia hạn trước ngày 20?', 'Được gia hạn sau ngày 20?']
    assert len({canonical_question(question) for question in questions}) == len(questions)


def test_long_retention_requires_actual_source_extract_not_model_validation():
    cache = AssistantAnswerCache(Settings(_env_file=None))
    source = 'Hội phí năm 2034 là 6.781.000 đồng cho 12 tháng. Không áp dụng ưu đãi khi gia hạn.'
    passages = [SimpleNamespace(content='[Biểu phí › Điều 3]\n' + source)]
    assert source_backed_answer(source, passages)
    assert not source_backed_answer('Hội phí năm 2034 là 1 đồng.', passages)
    assert not source_backed_answer('Tài liệu chưa xác nhận thông tin bạn hỏi.', passages)
    assert cache.retention(CachedAnswer(source, (), 'hash', 1, source_backed=True)) == 604800
    assert cache.retention(CachedAnswer(source, (), 'hash', 1)) == cache.settings.assistant_cache_seconds


@pytest.mark.parametrize('seconds', [30, 86400, 604800, 2592000])
def test_sa_retention_bounds_support_days(seconds):
    assert policy(cache_seconds=seconds).cache_seconds == seconds


def test_rewrite_recognition_is_narrow():
    assert rewrite_request('Giải thích dễ hiểu hơn')
    assert rewrite_request('Tóm tắt lại thành 3 ý')
    assert not rewrite_request('Tóm tắt thủ tục gia nhập mới')
    assert rewrite_request('Tôi chưa hiểu')
    assert dialogue_route('Tôi chưa hiểu') == 'CLARIFY'
    assert dialogue_route('Tôi chưa hiểu', history('Hội phí năm 2034 là bao nhiêu?')) == 'QUESTION'
