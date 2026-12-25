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
    value = re.sub(r"\s+", " ", value).strip() or re.sub(r"\s+", " ", message).strip().casefold()
    # Exact general requests only. A named section, exception or quantity stays distinct.
    if re.fullmatch(r"(?:tóm tắt (?:nội dung chính (?:của )?)?|nội dung chính (?:của )?)tài liệu(?: giúp tôi)?", value):
        return "tóm tắt tài liệu"
    return value


def folded_question(message):
    """Canonical question without Vietnamese accents ("phí hội viên" -> "phi hoi vien"); only for matching a
    question typed without accents to an accented one, never for comparing two accented questions."""
    value = unicodedata.normalize("NFD", canonical_question(message)).replace("đ", "d")
    return "".join(char for char in value if not unicodedata.combining(char))


def has_accents(message):
    value = unicodedata.normalize("NFD", message.casefold())
    return "đ" in value or any(unicodedata.combining(char) for char in value)


def typed(text):
    """Words with their accents: "trưởng" is not the name "Trường"."""
    return tuple(re.findall(r'[^\W_]+', unicodedata.normalize('NFC', text).casefold()))


def spelled(question):
    """How to split a text to compare it with this question: accents count when the question has them."""
    return typed if has_accents(question) else words


def substantive_question(message):
    # Remove only a social introduction, not the question that follows it.
    return re.sub(r"^(?:cảm ơn(?: bạn)?|xin chào|chào bạn)[,!.\s]+(?:(?:nhưng|vậy|thế|còn|cho tôi hỏi)\s+)?",
        '', message, flags=re.I).strip() or message
