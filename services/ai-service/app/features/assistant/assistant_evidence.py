"""Bounded generation and conservative discourse-reference selection."""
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
    # A reference to the currently selected document is not a reference to an old
    # conversation topic. This normalization is only for context selection.
    from app.features.assistant.assistant_grounding import words as folded_words
    context_message=re.sub(r'\b(?:tài liệu|tai lieu|văn bản|van ban) (?:này|nay|đang chọn|dang chon|đã chọn|da chon)\b|\b(?:this|selected) documents?\b',
        'document',message,flags=re.I)
    context_text=' '.join(folded_words(context_message))
    original_words=terms(context_message)
    referring = (bool(_REFERENCE_WORDS.intersection(original_words))
        or any(' '.join(folded_words(value)) in context_text for value in _REFERENCE_PHRASES)
        or bool(re.match(r'^(?:the thi\b|vay thi\b)',context_text))
        or any(value in context_text for value in ('biet them','noi ro hon','chi tiet hon','lan truoc',
            'tell me more','more details','please elaborate'))
        or bool(re.fullmatch(r'(?:(?:chon|choose) )?(?:(?:tai lieu|so|document|number) )?\d+',context_text))
        or bool(re.fullmatch(r'(?:(?:bang|sang|in|into) )?(?:tieng anh|tieng viet|english|vietnamese)',context_text))
        or bool(re.fullmatch(r'(?:tom tat|giai thich|viet|noi) lai',context_text)))
    stop={*folded_words(' '.join(_STOP)),'what','which','is','are','the','does','do','please','can','you','tell','me','and','about'}
    meaningful=set(context_text.split())-stop
    aspects={*folded_words(' '.join(_ASPECT_WORDS)),
        'how','much','when','where','cost','price','fee','deadline','time','duration','requirements',
        'con','giay','to','ho','so'}
    subjectless=bool(meaningful) and meaningful<=aspects
    return referring or subjectless or rewrite_request(message) or short_reply(message)
