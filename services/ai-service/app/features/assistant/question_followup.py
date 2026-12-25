"""A question that changes one thing of the question before it: "tiếng Anh thì sao" after "tên đề tài tiếng Việt là gì".

The new words take the place of the words of the same kind in the earlier question, and the reader gets that whole question. Left
to a small model, the same turn was answered about another subject. Words with nothing of their kind before them stay with it.
"""
import re

from app.features.assistant.numbered_sections import _path, caption
from app.features.assistant.table_evidence import fold

_OPENING = re.compile(r'^(?:(?:the|vay|roi|a|u|uh|ok|oke) )*(?:(?:the|vay|roi|con|va) )+')
_CLOSING = re.compile(r'(?: (?:thi sao|thi the nao|nua|nhi|a|vay|nhe))+$')
_LANGUAGE = re.compile(r'\b(?:(?:bang )?tieng (?:anh|viet)|english|vietnamese)\b')
_CODE = re.compile(r'\b(?:fe|fr|nfr|li|uc|br|bm|r|m) ?\d{1,3}\b')
_PLACE = re.compile(r'\b(?:phan|muc|chuong|dieu|khoan|bai|buoc|phu luc) (?:\d+(?: \d+)*|[ivx]+|[a-h])\b')
_ORDER = re.compile(r'\b(?:dau tien|dau|cuoi cung|cuoi|gan nhat|gan day nhat|moi nhat|cu nhat|thu (?:nhat|hai|ba|tu|nam|sau|\d{1,2}))\b')
_ORDERED = re.compile(rf'(?:(?:lan|dot|ban|ky|cai|phien ban|buoi|nguoi) )?{_ORDER.pattern}')
_NAMED = re.compile(r'\b(?:ten|name|title|tua|tieu de)\b')
# A quantity in place of another: "bao nhiêu MB", then "số trang".
_QUANTITY = re.compile(r'\b(?:bao nhieu|may) (\w+)')
_NUMBER_OF = re.compile(r'so (?!dien thoai|dt|tai khoan|nha|hieu|can cuoc|cccd|cmnd|lieu|phieu nao)(?P<what>(?:luong )?\w+(?: \w+)?)')
_ENDS = 'là có gì nào mấy ở được thì cua của tại trong khi tối ai đâu về đến từ cho mỗi sẽ đã bằng với và hay hoặc như theo gồm nói quy'.split()
# "Đề tài", "xe máy" and "vệ sinh" do not end where "tại", "mấy" and "về" do, so without accents those decide nothing.
_NOUN_ENDS = frozenset(_ENDS) | {fold(word) for word in _ENDS} - {'tai', 'may', 'da', 'dau', 'quy', 'tu', 've'}
_NO_HEAD = {fold(word) for word in _ENDS} | frozenset('mot hai ba nhung cac neu ke liet ten tieng con lan so nguoi cai'.split())
_ASKING = frozenset('gì nào ai đâu sao nhiêu mấy gi nao dau nhieu'.split())
_MOST_WORDS, _MOST_EARLIER = 7, 4


class _Words:
    """A text with the place of every word, so that what is found without accents is replaced as it was typed."""
    def __init__(self, text):
        self.text = text
        self.spans = [match for match in re.finditer(r'[^\W_]+', text)]
        self.plain = [fold(match.group()) for match in self.spans]
        self.folded = ' '.join(self.plain)

    def _at(self, position):
        return self.folded[:position].count(' ')

    def cut(self, start, end):
        """The words between two positions of the folded text, as typed."""
        first, last = self._at(start), self._at(end - 1)
        return self.text[self.spans[first].start():self.spans[last].end()]

    def put(self, start, end, words):
        first, last = self._at(start), self._at(end - 1)
        return self.text[:self.spans[first].start()] + words + self.text[self.spans[last].end():]


def _changed(question):
    """(the words that change something, whether the turn says that it goes on, whether it says so at once: "còn …")."""
    said = _Words(question)
    text = said.folded
    start = match.end() if (match := _OPENING.match(text + ' ')) else 0
    end = start + (match.start() if (match := _CLOSING.search(text[start:])) else len(text[start:]))
    if end <= start or start >= len(text):
        return '', False, False
    return said.cut(start, end), start > 0 or end < len(text), start > 0


def substituted(question, earlier, names=()):
    """The earlier question with the new words in it, or None. `names`: what the headings of the documents call."""
    new, going_on, opened = _changed(question)
    if not new or len(new.split()) > _MOST_WORDS or not earlier.strip():
        return None
    part, past = _Words(re.sub(r'^(?:tên|ten)\s+(?=ti[eế]ng\s)', '', new, flags=re.I)), _Words(earlier)
    new = part.text
    whole = None
    for kind, alone in ((_LANGUAGE, True), (_CODE, True), (_PLACE, False)):
        if kind.fullmatch(part.folded):
            old = list(kind.finditer(past.folded))
            if not alone and not going_on:
                return None
            if len(old) == 1:
                whole = past.put(*old[0].span(), new)
            elif not old and kind is _LANGUAGE and _NAMED.search(past.folded):
                whole = f"{earlier.strip(' ?.!')} {new}"
            return whole if whole and fold(whole) != past.folded else None
    if not going_on:
        return None
    if _ORDERED.fullmatch(part.folded):
        found, old = _ORDER.search(part.folded), list(_ORDER.finditer(past.folded))
        return past.put(*old[0].span(), part.cut(*found.span())) if len(old) == 1 else None
    known = {fold(name) for name in names}
    if part.folded in known:
        old = [match for name in sorted(known - {part.folded}, key=len, reverse=True) for match in re.finditer(rf'\b{re.escape(name)}\b', past.folded)]
        return past.put(*old[0].span(), new) if old else None
    if (count := _NUMBER_OF.fullmatch(part.folded)) and (old := _QUANTITY.search(past.folded)):
        return past.put(*old.span(1), part.cut(*count.span('what')))
    # "Mã nhóm" after "mã đề tài là gì", "tiền thuê" after "tiền cọc bao nhiêu": the noun that starts alike.
    typed, before = ([match.group().casefold() for match in text.spans] for text in (part, past))
    if len(typed) < 2 or part.plain[0] in _NO_HEAD or set(typed) & _ASKING:
        return None
    # "Quá hạn" and "quả dưa" start alike only without accents.
    accented = not new.isascii() and not earlier.isascii()
    head, words = (typed[0], before) if accented else (part.plain[0], past.plain)
    if head not in words:
        return None
    first = last = words.index(head)
    # "Đi học trễ 20 phút thì sao" is a question of its own; "điều kiện tốt nghiệp thì sao" starts like the one before.
    if not opened and len(typed) > (4 if part.plain[1:2] == past.plain[first + 1:first + 2] else 3):
        return None
    while last + 1 < len(before) and before[last + 1] not in _NOUN_ENDS and not (
            past.plain[last + 1] == 'bao' and past.plain[last + 2:last + 3] in (['nhieu'], ['lau'], ['gio'])):
        last += 1
    if last == first or last - first > 5:
        return None
    return earlier[:past.spans[first].start()] + new + earlier[past.spans[last].end():]


def question_followup(hits, question, earlier):
    """`earlier`: the questions before, latest first. Each may itself have leaned on the one before it."""
    names = {caption(label) for hit in hits for label in _path(hit)[-1:]}
    whole = ''
    for asked in reversed(earlier[:_MOST_EARLIER]):
        whole = substituted(asked, whole, names) or asked
    return substituted(question, whole, names)
