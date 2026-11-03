"""Cheap conversation routing. Facts still require fresh, authorized evidence."""
import re
import unicodedata

from app.features.assistant.assistant_grounding import words


def folded(message):
    return " ".join(words(message))


_ACKNOWLEDGEMENTS = {'ok', 'oke', 'dong y', 'duoc', 'duoc roi', 'vang', 'uh', 'u', 'roi', 'hieu roi', 'da hieu'}
_NEGATIVE_REPLIES = {'khong', 'khong a', 'khong nhe', 'khong nha', 'khong can', 'khong can nua',
    'khong cam on', 'khong can cam on', 'thoi', 'thoi khong can', 'chua', 'chua can'}
_ANSWERS = {'co', 'co a', 'co nhe', 'dung', 'dung roi', 'sai', 'sai roi', 'khong dung', 'khong phai'}


def short_reply(message):
    return folded(message) in (_ACKNOWLEDGEMENTS | _NEGATIVE_REPLIES | _ANSWERS)


def social_message(message):
    # Full utterances only: 'cảm ơn, nhưng hạn nộp?' must still retrieve evidence.
    value = folded(message)
    phrase = (r"(?:(?:xin )?chao(?: ban)?|chao buoi (?:sang|toi|chieu)|hello|hi|"
              r"(?:toi |minh )?cam on(?: ban)?(?: rat)?(?: nhieu)?(?: lam)?|thank you|thanks|"
              r"tam biet|hen gap lai|chuc (?:ban )?(?:buoi sang|buoi toi|mot ngay) tot lanh)"
              r"(?: nhe| nha| a| nhe ban)?")
    return bool(re.fullmatch(r"(?:(?:ok|oke) )?" + phrase, value)) or (
        not value and bool(re.search(r'[\U0001f300-\U0001faff]', message)) and len(message) <= 16)


def dialogue_route(message, history=()):
    if social_message(message):
        return "SOCIAL"
    value = folded(message)
    if value in {'ban la ai', 'ban lam duoc gi', 'ban giup duoc gi', 'ban co the giup gi'}:
        return 'SOCIAL'
    if short_reply(message):
        last = next((row for row in history if row.role == "ASSISTANT"), None)
        if last and getattr(last, 'citations', ()):
            prior = next((row for row in history if row.role == 'USER' and not short_reply(row.content)), None)
            if value in _NEGATIVE_REPLIES and prior and social_message(prior.content):
                # Recover an existing thread polluted by the old social-to-RAG bug.
                return 'CLOSE'
            # A denial/yes/no can refer to a sourced domain answer or question.
            # Keep the subject and re-read evidence; never search 'không' alone.
            return 'SOCIAL' if value in _ACKNOWLEDGEMENTS and '?' not in last.content else 'QUESTION'
        if value in _NEGATIVE_REPLIES:
            return 'CLOSE' if last is not None else 'CLARIFY'
        # 'OK' does not actually choose an option in a clarifying question.
        return 'CLARIFY' if (last and '?' in last.content) or (not last and value in _ANSWERS) else 'SOCIAL'
    if value in {'bao nhieu', 'phi', 'han nop', 'khi nao', 'o dau', 'the nao', 'cai gi', 'la sao'} or rewrite_request(message):
        # Social exchanges alone are not a subject for factual follow-ups.
        has_subject = any(row.role == 'USER' and not short_reply(row.content) and not rewrite_request(row.content)
            and dialogue_route(row.content) == 'QUESTION' for row in history)
        if not has_subject:
            return 'CLARIFY'
    return "QUESTION"


def rewrite_request(message):
    value = folded(message)
    return value in {'toi khong hieu', 'minh khong hieu', 'toi chua hieu', 'minh chua hieu', 'chua hieu', 'khong hieu',
        'ngan gon hon', 'de hieu hon', 'noi lai di'} or bool(re.fullmatch(
        r"(?:hay |ban |giup toi )?(?:noi|viet|giai thich|tom tat|trinh bay) "
        r"(?:lai )?(?:ngan gon(?: hon)?|de hieu(?: hon)?|don gian(?: hon)?|thanh [1-5] y)(?: nhe)?", value))


def bounded_history(history, budget):
    """Newest complete pairs only. Setting history to zero disables all memory paths."""
    selected, used = [], 0
    for index in range(0, len(history) - 1, 2):
        assistant, user = history[index:index + 2]
        if assistant.role != 'ASSISTANT' or user.role != 'USER' or assistant.execution_id != user.execution_id:
            break
        size = len(assistant.content) + len(user.content)
        if used + size > budget:
            break
        selected.extend((assistant, user))
        used += size
    return selected


# Opening address/politeness ("ad ơi, cho em hỏi …") and closing particles ("… ạ", "… vậy nhé") carry no meaning.
# Accented and unaccented spellings; unaccented words that are also real words ("the", "vay") are not listed.
_ADDRESS = r"(?:ad|admin|bạn|trợ lý|chị|anh|em|ban|tro ly|chi)\s+(?:ơi|oi)"
_PERSON = r"(?:tôi|mình|em|anh|chị|cháu|tớ|toi|minh|chau)"
_OPENING = re.compile(
    rf"^(?:(?:{_ADDRESS}|xin|vui lòng|vui long|làm ơn|lam on|hỏi chút|hỏi xíu|hoi chut|hoi xiu)\s*,?\s*)*"
    rf"(?:(?:cho\s+(?:{_PERSON}\s+)?(?:hỏi|hoi|biết|biet)(?:\s+(?:chút|xíu|chut|xiu|với|voi))?"
    rf"|(?:giúp|giup)\s+(?:{_PERSON}\s+)?(?:biết|biet)(?:\s+(?:với|voi))?"
    rf"|{_PERSON}\s+(?:muốn|muon|cần|can)\s+(?:hỏi|hoi|biết|biet))(?:\s+là|\s+la)?\s*[:,]?\s*)?")
_CLOSING = re.compile(r"(?:\s*[.!?,…]*\s*(?:ạ|à|nhé|nha|nhe|nhỉ|vậy|thế|hả|ha|ơi|oi|với|voi)(?=$|[\s.!?,…]))+$")


def canonical_question(message):
    """Remove presentation/politeness only, never negation, names, amounts or conditions.

    No vector similarity or unordered bag of words: those can confuse 'trước/sau',
    'được/không được', total/unit prices, or two otherwise similar programs. Punctuation between words goes;
    separators inside numbers ("1.500.000", "1,5") stay.
    """
    value = re.sub(r"\s+", " ", message).strip().casefold()
    value = _OPENING.sub("", value, count=1)
    value = _CLOSING.sub("", re.sub(r"[\s.!?,…]+$", "", value))
    value = re.sub(r"(?<!\d)[.,](?!\d)|[!?;:…\"“”'‘’()\[\]]", " ", value)
    return re.sub(r"\s+", " ", value).strip() or re.sub(r"\s+", " ", message).strip().casefold()


def folded_question(message):
    """Canonical question without Vietnamese accents ("phí hội viên" -> "phi hoi vien"); only for matching a
    question typed without accents to an accented one, never for comparing two accented questions."""
    value = unicodedata.normalize("NFD", canonical_question(message)).replace("đ", "d")
    return "".join(char for char in value if not unicodedata.combining(char))


def has_accents(message):
    value = unicodedata.normalize("NFD", message.casefold())
    return "đ" in value or any(unicodedata.combining(char) for char in value)


def substantive_question(message):
    # Remove only a social introduction, not the question that follows it.
    return re.sub(r"^(?:cảm ơn(?: bạn)?|xin chào|chào bạn)[,!.\s]+(?:(?:nhưng|vậy|thế|còn|cho tôi hỏi)\s+)?",
        '', message, flags=re.I).strip() or message


def dialogue_instruction(message, route=None):
    value = folded(message)
    if route == 'CLOSE' or value in {'tam biet', 'hen gap lai'}:
        task = ('Cuộc trò chuyện kết thúc. Chào tạm biệt và chúc người trò chuyện một ngày tốt lành. '
            'Chỉ một lời chào kết thúc bằng dấu chấm hoặc dấu chấm than. Ví dụ cách nói: Hẹn gặp lại bạn!')
    elif 'cam on' in value or value in {'thanks', 'thank you'}:
        task = 'Đáp lại lời cảm ơn, thể hiện bạn vui vì đã giúp được họ. Ví dụ cách nói: Rất vui được giúp bạn! Không hỏi thêm.'
    elif (route or dialogue_route(message)) == 'CLARIFY':
        task = ('Hỏi tên nội dung cần tra cứu. Ví dụ: Bạn muốn hỏi về khoản phí, hồ sơ hay chương trình nào? '
            'Không hỏi người đó đáp án, số tiền hay ngày nộp; đó là thông tin họ đang cần bạn tra cứu.')
    elif value in {'ban la ai', 'ban lam duoc gi', 'ban giup duoc gi', 'ban co the giup gi'}:
        task = ('Giới thiệu bạn giúp tra cứu tài liệu của hiệp hội. Ví dụ cách nói: '
            'Tôi giúp bạn tìm thông tin, tóm tắt và giải thích quy chế, hội phí và thủ tục của hiệp hội.')
    elif 'chao' in value or value in {'hi', 'hello'}:
        task = 'Chào lại và mời họ đặt câu hỏi về hiệp hội. Ví dụ cách nói: Chào bạn! Bạn cần tra cứu nội dung gì về hiệp hội?'
    else:
        task = 'Đáp lại lời xác nhận một cách thân thiện, không tự mở chủ đề khác.'
    return (
        'Bạn là trợ lý hỏi đáp của hiệp hội, nói tiếng Việt có dấu, không xen chữ Trung hay tiếng Anh. '
        + task + ' Chỉ viết lời đáp trực tiếp cho người trò chuyện, một hoặc hai câu ngắn. Không phân tích ý định, '
        'không thêm số tiền, thời hạn, dữ kiện hiệp hội hay hướng dẫn nội bộ.'
    )


def dialogue_command(request, message, settings, *, route=None, history=()):
    from app.prompts.registry import PromptContract
    from app.features.execution.schemas import ExecutionRequest, Message
    prompt = PromptContract('assistant.grounded', 'dialogue-v3', dialogue_instruction(message, route))
    messages = [Message(role='system', content=prompt.instruction)]
    if short_reply(message):
        # One private owned exchange explains what 'không/có/OK' answers.
        # Never send an orphan assistant turn or old sourced facts on this path.
        budget = min(600, settings.assistant_history_max_chars, settings.conversation_history_max_chars,
            max(0, settings.conversation_input_max_chars - len(prompt.instruction) - len(message)))
        recent = bounded_history(history[:2], budget)
        if recent and not getattr(recent[0], 'citations', ()):
            messages.extend((Message(role='user', content=recent[1].content), Message(role='assistant', content=recent[0].content)))
    messages.append(Message(role='user', content=message))
    command = ExecutionRequest(tenant_id=request.tenant_id, capability=prompt.key,
        correlation_id=request.correlation_id, idempotency_key=request.idempotency_key,
        requested_max_output_tokens=settings.dialogue_output_tokens,
        # Roles already separate trusted instructions from this social-only input;
        # no RAG block/delimiter is needed or echoed by a small local model.
        messages=tuple(messages))
    return command, prompt
