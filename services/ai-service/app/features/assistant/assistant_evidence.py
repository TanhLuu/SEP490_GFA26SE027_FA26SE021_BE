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


def followup_query(message, history):
    """Retrieval text for a chat turn in the open conversation. Only a real follow-up searches with the previous
    question: one that points back ("gói đó thì sao?", "còn gia hạn?") or asks only about an aspect without naming a
    subject ("Hạn nộp?"). A question naming its own subject ("Hội phí?", "Phí sự kiện?") is searched on its own, so a
    new topic never mixes with the old one. Earlier answers are never copied into the search."""
    from app.features.assistant.assistant_dialogue import substantive_question
    message = substantive_question(message)
    if not needs_previous_context(message):
        return message[:2048]
    previous = previous_subject(history)
    return (message + "\n" + previous)[:2048] if previous else message[:2048]


def previous_subject(history):
    """Keep the named topic across short follow-ups and social interludes, not old AI claims."""
    from app.features.assistant.assistant_dialogue import dialogue_route, short_reply
    selected, length = [], 0
    for row in history:
        if row.role != 'USER' or dialogue_route(row.content) == 'SOCIAL' or short_reply(row.content):
            continue
        content = row.content[:512]
        if length + len(content) > 1024:
            break
        selected.insert(0, content)
        length += len(content)
        if not needs_previous_context(row.content):
            break
    return '\n'.join(selected)


def needs_previous_context(message):
    from app.features.assistant.assistant_dialogue import rewrite_request, substantive_question, short_reply
    message = substantive_question(message)
    folded = message.casefold()
    words = terms(message)
    referring = bool(_REFERENCE_WORDS.intersection(words)) or any(value in folded for value in _REFERENCE_PHRASES)
    subjectless = bool(question_terms(message)) and set(question_terms(message)) <= _ASPECT_WORDS
    return referring or subjectless or rewrite_request(message) or short_reply(message)


def contextual_message(message, history):
    """Make the current follow-up and its subject explicit, without copying old
    assistant claims into the current question. This text is still USER data.
    """
    previous = previous_subject(history)
    if not previous or not needs_previous_context(message):
        return message
    return ("Câu hỏi hiện tại: " + message + "\nCâu hỏi trước, chỉ dùng để xác định chủ đề: " + previous)


def verbatim_answer(question, citations, allowed_documents):
    # Direct answers require one document in scope, or an explicit quoted document title.
    # Ambiguous, comparative and broad synthesis questions always take the normal grounded path.
    if not any(value in question.casefold() for value in ("bao nhiêu", "khi nào", "ngày nào", "hạn đăng ký", "mấy người")):
        return None
    scoped = _document_scope(question, citations, allowed_documents)
    if scoped is None:
        return None
    question, selected = scoped
    wanted = set(question_terms(question))
    if len(wanted) < 2:
        return None
    candidates = set()
    for citation in selected:
        for sentence in re.split(r"\n+|(?<=[.!?])\s+", citation.excerpt):
            sentence = sentence.strip()
            if not 10 <= len(sentence) <= 600 or not re.search(r"\d", sentence):
                continue
            if len(wanted.intersection(question_terms(sentence))) / len(wanted) >= .8:
                candidates.add(sentence)
    return next(iter(candidates)) if len(candidates) == 1 else None


def _document_scope(question, citations, allowed_documents):
    target = None
    quoted = re.findall(r'["“]([^"”]{8,256})["”]', question)
    if quoted:
        matches = {item.external_document_id for item in citations if item.title and any(value.casefold() in item.title.casefold() for value in quoted)}
        if len(matches) != 1:
            return None
        target = next(iter(matches))
        for value in quoted:
            question = question.replace(value, "")
    else:
        if len(allowed_documents or ()) != 1:
            return None
        target = str(allowed_documents[0])
    selected = tuple(item for item in citations if str(item.external_document_id) == str(target))
    return (question, selected) if selected else None


def insufficient_answer(question, citations, allowed_documents):
    """An explicit absence of information must never become a categorical negative."""
    scoped = _document_scope(question, citations, allowed_documents)
    if scoped is None:
        return None
    question, selected = scoped
    wanted = question_terms(question)
    # Generic subject phrases do not identify the missing fact. For example,
    # absence of a company shortlist says nothing about delegate counts.
    generic = {("doanh", "nghiệp"), ("chương", "trình"), ("hiệp", "hội"), ("tài", "liệu"), ("tham", "dự")}
    pairs = set(zip(wanted, wanted[1:])) - generic
    if not pairs:
        return None
    markers = ("không cung cấp", "chưa cung cấp", "không xác nhận", "chưa xác nhận", "không có thông tin", "không có căn cứ")
    for citation in selected:
        for sentence in re.split(r"\n+|(?<=[.!?])\s+", citation.excerpt):
            folded = sentence.casefold()
            if not any(marker in folded for marker in markers):
                continue
            available = question_terms(sentence)
            if pairs.intersection(zip(available, available[1:])):
                return "Tài liệu hiện có chưa xác nhận thông tin bạn hỏi. Vui lòng liên hệ hiệp hội để được xác minh."
    return None


def extractive_summary(question, citations, allowed_documents, evidence):
    """A short extract of retrieved passages, never a claim to summarize an entire library."""
    if "tóm tắt" not in question.casefold() or len(allowed_documents or ()) != 1:
        return None
    if not citations or any(str(item.external_document_id) != str(allowed_documents[0]) for item in citations):
        return None
    # An overview is safe here; targeted summaries/comparisons still need grounded generation.
    generic = set(question_terms("tóm tắt ngắn gọn nội dung chính thông tin chương trình tài liệu và những điều doanh nghiệp cần lưu ý này đó"))
    if set(question_terms(question)) - generic:
        return None
    candidates, seen = [], set()
    for paragraph in evidence.splitlines():
        for sentence in re.split(r"(?<=[.!?])\s+", paragraph):
            sentence = sentence.strip()
            if not 60 <= len(sentence) <= 400 or not sentence.endswith((".", "!", "?")) or sentence in seen:
                continue
            seen.add(sentence)
            candidates.append(sentence)
    if not candidates:
        return None
    selected, used = [], 0
    for sentence in candidates:
        if used + len(sentence) > 1600 or len(selected) == 5:
            break
        selected.append(sentence)
        used += len(sentence)
    return "Thông tin chính trong phần tài liệu tìm được:\n\n" + "\n\n".join(selected)
