"""Whole-message courtesy turns (greeting, thanks/acknowledgement, goodbye) recognised without a model call.

Small local models misread casual Vietnamese such as "lô", "hê lô" or "rồi" as out-of-scope requests. Only a
message made entirely of courtesy words matches; any content word ("chào, phí bao nhiêu?") still goes to the
planner, and so does every message while the assistant is waiting for an answer to its own question. This is a
speech-act recogniser, not a question-to-answer table: the reply text still comes from the scope presenter.
"""
import re
import unicodedata

_MAX_CHARS = 60

# Normalised (lower case, no accents, repeated letters collapsed) phrases of at most three words.
_PHRASES = {
    'GREETING': ['lo', 'alo', 'a lo', 'halo', 'helo', 'he lo', 'hi', 'hey', 'chao', 'xin chao', 'chao chao'],
    'ACK': ['ok', 'oke', 'okie', 'oki', 'okay', 'roi', 'ok roi', 'oke roi', 'dung roi', 'duoc', 'duoc roi',
            'u', 'um', 'uh', 'uk', 'vang', 'da', 'da vang', 'cam on', 'thanks', 'thank', 'thank you', 'thanks you',
            'tks', 'thx', 'cam on ban', 'tuyet', 'hay qua'],
    'CLOSE': ['bai', 'bye', 'bai bai', 'bye bye', 'tam biet', 'goodbye', 'good bye', 'hen gap lai', 'chao tam biet'],
}
# Address words and particles that do not change the speech act ("chào bạn", "cảm ơn nhiều nha", "dạ ạ").
_FILLERS = {'a', 'ah', 'nhe', 'nha', 'nhen', 'nhoa', 'oi', 'ban', 'ad', 'admin', 'em', 'anh', 'chi', 'tro', 'ly',
            'bot', 'nhieu', 'nhiu', 'lam', 'qua', 'rat', 'nhe', 'he', 'hihi', 'haha', 'hehe'}
_PRIORITY = ('CLOSE', 'ACK', 'GREETING')


def _normalise(text: str) -> list[str]:
    value = unicodedata.normalize('NFD', text.casefold()).replace('đ', 'd')
    value = ''.join(c for c in value if not unicodedata.combining(c))
    words = re.findall(r'[a-z]+', value)
    # "hellooo", "okkk", "byeee" -> one letter per run; phrases above are stored the same way.
    return [re.sub(r'(.)\1+', r'\1', word) for word in words]


_INDEX = {tuple(_normalise(phrase)): act for act, phrases in _PHRASES.items() for phrase in phrases}


def social_act(message: str) -> str | None:
    """GREETING, ACK or CLOSE when the whole message is courtesy; otherwise None."""
    if message and len(message) <= _MAX_CHARS and not re.search(r'\d', message):
        phrase = ' '.join(_normalise(message))
        if phrase in {'ban la ai', 'tro ly la ai', 'ban ten gi'}:
            return 'IDENTITY'
        if phrase in {'ban co the lam gi', 'ban lam duoc gi', 'ban lam duoc nhung gi', 'ban giup duoc gi', 'ban co the giup toi nhung gi'}:
            return 'HELP'
    if not message or len(message) > _MAX_CHARS or re.search(r'\d|\?', message):
        return None
    words = _normalise(message)
    if not words:
        return None
    acts, index = set(), 0
    while index < len(words):
        for size in (3, 2, 1):
            act = _INDEX.get(tuple(words[index:index + size]))
            if act:
                acts.add(act)
                index += size
                break
        else:
            if words[index] not in _FILLERS:
                return None
            index += 1
    return next((act for act in _PRIORITY if act in acts), None)
