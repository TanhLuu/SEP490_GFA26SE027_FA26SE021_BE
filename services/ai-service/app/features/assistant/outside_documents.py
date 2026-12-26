"""A question the documents have nothing to do with: "Thủ đô nước Pháp là gì?".

A model answers it from what it knows, and the answer would then stand above a line of the document that says no such thing.
Two signs have to meet before an answer is dropped: the question is far from every passage, and nothing the answer says is
written there – no name, no amount, no two words in a row. Each of them alone also happens to a good answer: a short question
is far from a long passage, and a Vietnamese answer shares few words with an English document.
"""
import re

from app.core.vietnamese_policy import vietnamese_word
from app.features.assistant.assistant_grounding import words
from app.features.assistant.assistant_query_translation import search_terms
from app.features.execution.output_validation import evidence_numbers

# Below this no question of the measured documents was about them, but for a few very short ones; those are kept by their words.
FAR = .32

_SMALL_WORDS = ('là và của các những một được bị phải có cho với trong ngoài khi nếu thì mà này đó để từ đến vào tại ở ra lên trên dưới theo sẽ '
                'đã đang cần sau trước không chưa bạn chúng tôi họ hoặc cũng như về do bằng mỗi tất cả rất việc sự người gì nào ai đâu mấy bao nhiêu '
                'sao thế lâu giờ hay nên thêm nữa cái con chiếc tài liệu nguồn thông tin câu hỏi phép')
_SMALL = frozenset(_SMALL_WORDS.split())  # With their accents: "chó" is no "cho".
_LITTLE = frozenset(words(_SMALL_WORDS))
_ASKING = frozenset('many much long often please tell name called give about there been being get you your need want can cannot anything something used allowed permitted possible able including'.split())
_SUM = re.compile(r'^\W*\d[\d.,]*\s*(?:[-+x×*/:]|cộng|trừ|nhân|chia)\s*(?:cho |với )?\d[\d.,]*\s*(?:=|bằng|là|\?|$)', re.I)


def _pairs(text):
    said = words(text)
    return {(first, second) for first, second in zip(said, said[1:])
            if not (first in _LITTLE and second in _LITTLE or first.isdigit() or second.isdigit())}


def _names(text):
    """What reads the same in every language: "PayOS", "LCX-204", "SA"."""
    return {token.casefold() for token in re.findall(r'[^\W_][\w-]*', text)
            if token.isascii() and not token.isdigit() and (token.isupper() and len(token) > 1 or len(token) > 2 and not vietnamese_word(token))}


def _amounts(text):
    """{("50", "trang")}: a figure with what it counts. Alone it proves nothing: any log has a "10/9" for the day somebody asks about."""
    return {(figure.rstrip('.,'), words(unit)[0]) for figure, unit in re.findall(r'(\d[\d.,]*) ?([^\W\d_]+)', text)}


def arithmetic(question):
    return bool(_SUM.match(question))


def _telling(text):
    return set(re.findall(r'[^\W_]+', text.casefold())) - _SMALL


def _in_one_sentence(question, text):
    """"Nuôi chó có được không?" and "Chó thì không được nuôi.": the same words the other way round."""
    asked = _telling(question)
    return len(asked) > 1 and any(asked <= _telling(sentence) for sentence in re.split(r'[.;!?\n]', text))


def nothing_written(question, answer, text, title=''):
    """Whether the document holds neither what is asked nor anything the answer says.

    title: "không được hút thuốc theo quy tắc Hillcrest" names the document, which proves nothing.
    """
    held, named = _pairs(text), _names(question)
    if named and not named & _names(text):
        return True  # "Elon Musk làm nghề gì?" answered with the work of somebody else.
    if (_names(answer) - _names(title)) & _names(text):
        return False
    asked = _pairs(question)
    if len(asked & held) > 1 and 2 * len(asked & held) >= len(asked):
        return False  # "Phó trưởng nhà là ông Sáng phải không?" is itself what the document writes.
    if _in_one_sentence(question, text):
        return False
    amounts = (_amounts(answer) - _amounts(question)) & _amounts(text)
    if amounts and (asked & held or any(unit in words(question) and unit not in _LITTLE for _, unit in amounts)):
        return False
    said = len((_pairs(answer) - asked) & held)
    return not (said > 1 or said and asked & held)


def shares_a_word(question, answer):
    """An answer that shows a sentence of the document in Vietnamese: "Chó có được vào không?" and "Chó không được phép vào"."""
    return bool(_telling(question) & _telling(answer))


def asked_about(english, answer, text, least=.6):
    """Whether an English document writes most of the words of the question, once that is in English. With the figure of the
    answer in the document fewer are enough: "gia hạn" may be translated as "cancel" where the contract says "renew".

    least: the share of the words. "Can fireworks be ignited?" has only one that a rule about fireworks needs.
    """
    held = {_stem(word) for word in re.findall(r'[a-z]+', text.casefold())}
    asked = {_stem(word) for word in search_terms([english]) if word not in _ASKING and _stem(word) not in _ASKING}
    figure = any(len(number) > 1 for number in evidence_numbers(answer) & evidence_numbers(text))
    return bool(asked & held) and len(asked & held) >= (min(.4, least) if figure else least) * len(asked)


def _stem(word):
    return re.sub(r'(?:ies|es|s|ed|ing|e|y)$', '', word) if len(word) > 4 else word.rstrip('s')
