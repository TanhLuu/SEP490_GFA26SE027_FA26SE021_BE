"""Bounded generation and conservative verbatim answers; no extra LLM verifier call."""
import re
import unicodedata

from app.features.knowledge.retrieval_ranking import terms

_STOP = frozenset("tôi bạn cho hỏi hãy là của về và có không bao nhiêu khi nào theo trong được để các những một này đó thì ra sao giúp cần mỗi".split())


def question_terms(text):
    return tuple(token for token in terms(text) if token not in _STOP)


SHORT_QUESTION_WORDS = 15
SHORT_ANSWER_MIN_TOKENS = 160


def output_token_limit(message, settings, *, operation=None):
    folded = "".join(char for char in unicodedata.normalize("NFD", message.casefold()) if unicodedata.category(char) != "Mn")
    detailed = operation in {'EXPLAIN','COMPARE','SUMMARIZE_SECTION','SUMMARIZE_DOCUMENT'} or any(value in folded for value in ('tom tat', 'tong hop', 'so sanh', 'chi tiet', 'phan tich', 'liet ke')) or message.count('?') > 1
    style = getattr(settings, 'assistant_answer_style', 'STANDARD')
    cap = settings.assistant_summary_max_output_tokens if detailed else settings.assistant_max_output_tokens
    if operation is None and not detailed and len(message.split()) <= SHORT_QUESTION_WORDS:
        # A short single question ("Hội phí hạng Vàng bao nhiêu?") needs a short answer; a smaller budget bounds
        # generation time. Answers that still reach it keep their finished sentences (finish_or_trim).
        cap = max(SHORT_ANSWER_MIN_TOKENS, cap // 2)
    if style == 'CONCISE':
        return max(128, cap * 3 // 4)
    return min(settings.assistant_summary_max_output_tokens, cap * 3 // 2) if style == 'DETAILED' else cap


def independent_question(message):
    """Conservative sharing: explicit subjects, no references, personal details, IDs, or follow-up aspects."""
    from app.features.assistant.assistant_dialogue import canonical_question, dialogue_route, short_reply
    message = canonical_question(message)
    if short_reply(message) or dialogue_route(message) != 'QUESTION':
        return False
    words = terms(message)
    folded = message.casefold()
    if {'tôi', 'mình', 'tớ', 'ta', 'chúng', 'bạn'}.intersection(words):
        return False
    personal = ('của tôi', 'tài khoản', 'doanh nghiệp tôi', 'công ty tôi', 'tôi đã', 'tôi có', 'hồ sơ của', 'đơn của', 'mã số thuế', '@')
    if any(part in folded for part in personal) or re.search(r'\b\d{6,}\b', message):
        return False
    return not needs_previous_context(message) and len(question_terms(message)) >= 2


# Words that point back to something said before ("gói đó", "còn …", "điều kia").
_REFERENCE_WORDS = frozenset("này đó kia ấy đấy nó còn that those it".split())
_REFERENCE_PHRASES = ("thì sao", "như trên", "ở trên", "nói trên", "câu trước", "vừa rồi", "vừa nói", "tiếp theo",
    "vừa gửi", "vừa hỏi", "đã nói", "đã hỏi", "did i give", "did i tell", "previous question")
# Syllables that only ask about an aspect (when, how much, how, where, conditions…) without naming a subject.
_ASPECT_WORDS = frozenset((
    "hạn nộp đóng phí giá mức thời gian lúc ngày giờ địa điểm ở đâu cách thức điều kiện yêu cầu thủ tục "
    "đăng ký gia chi tiết cụ thể số lượng tối đa thiểu ai gì nào lâu nữa thêm trước sau bắt đầu kết thúc chót thế như kỳ mới từ đâu"
).split())


def needs_previous_context(message):
    from app.features.assistant.assistant_dialogue import rewrite_request, substantive_question, short_reply
    message = substantive_question(message)
    folded = message.casefold()
    words = terms(message)
    referring = bool(_REFERENCE_WORDS.intersection(words)) or any(value in folded for value in _REFERENCE_PHRASES)
    subjectless = bool(question_terms(message)) and set(question_terms(message)) <= _ASPECT_WORDS
    return referring or subjectless or rewrite_request(message) or short_reply(message)
