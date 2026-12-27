"""A section asked for by its number alone or by its place: "tóm tắt I", "còn III thì sao", "phần B", "chương cuối", "phần thứ hai".

The readers know a section by its kind and number, "phần I" or "mục 2". Here the kind the document itself uses is put in front of a
number that stands alone, before anything else reads the question. A number that may count something ("tóm tắt 5 ý chính") stays.
"""
import re

from app.core.vietnamese_policy import fold
from app.features.assistant.document_sections import section_text
from app.features.assistant.numbered_sections import _DOCUMENT_TYPES, _heading, _KINDS, _number, _outline, caption, document_reference, scoped_hits

_TOKEN = re.compile(r'\d+(?:[.,:/]\d+)*%?|[^\W_]+')
_LARGE, _SMALL, _LETTER = re.compile(r'[IVX]{1,5}|[ivx]{2,5}|i'), re.compile(r'[1-9]\d?'), re.compile(r'[A-H]')
_LETTERED = re.compile(r'(?:(?:phần|mục|part|section)\s+)?([A-H])\s*[.):–-]\s*(?=\S)', re.I)
_ROMAN = re.compile(r'(?:[^\W\d]+\s+)?[IVX]+\s*(?:[.):–-]|$)')
_SHOWING = re.compile(r'\b(?:tom (?:tat|luoc)|tong hop|khai quat|giai thich|phan tich|trinh bay|mo ta|noi (?:ro|ve|ky)|noi dung|chi tiet|doc|xem|y chinh)\b')
_BEFORE = frozenset('tu tom tat luoc tong hop khai quat giai thich phan tich trinh bay mo ta noi ro ky hon chi tiet ve cho toi minh em anh biet xem doc hay giup nhe nho ban xin vui long '
                    'dung y chinh cua con the vay roi va voi a ok muon cu ngan gon nhanh lai tiep'.split()) | _KINDS.keys()
# What may stand right behind the number of a section; any other word is what the number counts.
_NEXT = frozenset('noi viet ghi quy co la gom bao thi di giup cho nhe nha a vay trong cua theo o voi va ngan that de bang ra nua khong nhu'.split())
_AFTER = _NEXT | _BEFORE | _DOCUMENT_TYPES | frozenset('gi dinh nhung sao nao cach day du rong nay do ay duoc hieu tieng viet ma u ha chi'.split())
_IS_FIGURE = re.compile(r'(?:co )?(?:nghia )?la (?:cai )?gi\b|(?:co )?nghia\b')
_TOLD = re.compile(r'(?:noi|viet|ghi|quy dinh|co|gom|bao gom)\b.*\bgi\b')


_COUNTED = dict(mot=1, hai=2, ba=3, bon=4, nam=5, sau=6, bay=7, tam=8, chin=9, muoi=10)
_ORDERED = _COUNTED | dict(nhat=1, nhi=2, tu=4)
_PLACE = re.compile(rf"""(?:(?P<count>[2-9]|{'|'.join(_COUNTED)}) )?(?P<kind>{'|'.join(_KINDS)}) (?:thu (?P<nth>{'|'.join(_ORDERED)}|\d{{1,2}})|(?P<first>dau tien|dau)|(?P<near>(?:ke|ap|gan|giap|sat|truoc) (?:cuoi|chot)(?: cung)?)|(?P<middle>(?:o |chinh )?giua)|(?P<last>cuoi cung|cuoi|sau cung|chot)|(?P<said>{'|'.join(_COUNTED)}))(?= |$)""")
_OWN_KIND = frozenset(_KINDS.values())  # "Mức đầu tiên" is no "mục".


def _placed(hits, question):
    """"Chương cuối", "phần thứ hai", "hai mục đầu", "điều một" with the number or the name of the heading that stands there."""
    words = list(_TOKEN.finditer(question))
    plain = [fold(word[0]) for word in words]
    match = _PLACE.search(' '.join(plain))
    if not match:
        return None
    first = len(' '.join(plain)[:match.start()].split())
    last = first + len(match[0].split())
    kind, at = match['kind'], first + bool(match['count'])
    scope, rest = scoped_hits(question, hits, document_reference(section_text(question)))
    left = set(rest.split())
    before, after = ([word for word in part if word in left] for part in (plain[:first], plain[last:]))
    if (not words[at][0].isascii() and words[at][0].casefold() not in _OWN_KIND or set(before) - _BEFORE or set(after) - _AFTER
            or match['count'] and not (match['first'] or match['last']) or len({hit.document_id for hit in scope}) != 1):
        return None  # "Điều đầu tiên cần làm là gì".
    if match['said']:
        put = f"{words[at][0]} {_COUNTED[match['said']]}"
        return question[:words[at].start()] + put + question[words[last - 1].end():]
    labels = _siblings(scope, kind)
    if not labels:
        return None
    count = int(match['count']) if (match['count'] or '').isdigit() else _COUNTED.get(match['count'], 1)
    if match['nth']:
        nth = int(match['nth']) if match['nth'].isdigit() else _ORDERED[match['nth']]
        numbers = [heading and heading[1] for heading in map(_heading, labels)]
        chosen = [label for label, number in zip(labels, numbers) if number == str(nth)] if all(numbers) else labels[nth - 1:nth]
        if not chosen:
            return f'{question[:words[at].start()]}{words[at][0]} {nth}{question[words[last - 1].end():]}'  # There is none, and that is the answer.
    elif match['near'] or match['middle']:
        chosen = labels[-2:-1] if match['near'] else labels[len(labels) // 2:len(labels) // 2 + 1] if len(labels) % 2 else []
        if match['count'] or not chosen:
            return None  # Of four sections none is the one in the middle.
    else:
        chosen = labels[:count] if match['first'] else labels[-count:]
    said = []
    for label in chosen:
        heading = _heading(label)
        written = heading and re.search(r'(?<![^\W_])(?:\d+(?:\.\d+)*|[IVXLC]+)(?![^\W_])', label)
        own = _KINDS[heading[0]] if heading and heading[0] else 'phần' if _ROMAN.match(label) else 'mục'
        said.append(f'{own} {written[0]}' if written else f"phần {mark.string[mark.end():].strip() if (mark := _LETTERED.match(label)) else caption(label)}")
    if len(said) > 1 and not all(re.search(r'\d$|[IVXLC]$', one) for one in said):
        return None
    return question[:words[first].start()] + ' và '.join(said) + question[words[last - 1].end():]


def _siblings(hits, kind):
    """The headings a "phần", "mục" or "điều" may be, in reading order: those of that name, or else the first level that has several."""
    levels = {}
    for _, path in _outline(hits):
        levels.setdefault(len(path), {}).setdefault(path[-1], None)
    named = [label for level in sorted(levels) for label in levels[level] if (heading := _heading(label)) and heading[0] == kind]
    if named:
        return named
    if kind in ('dieu', 'bai'):
        return []
    several = [list(labels) for _, labels in sorted(levels.items()) if len(labels) > 1]
    small = [labels for labels in several if sum(bool(re.match(r'\d', label)) for label in labels) > 1] if kind == 'muc' else []
    # "1., 2." below "II." alone are no more the sections of a report than its "I." to "V.".
    return max(small[0], several[0], key=len) if small else next(iter(several), [])


def _numbers(question):
    """(the words, {position: (number, how it is written, the kind in front of it)})."""
    words, found = list(_TOKEN.finditer(question)), {}
    for index, word in enumerate(words):
        before = fold(words[index - 1][0]) if index else ''
        how = 'large' if _LARGE.fullmatch(word[0]) else 'small' if _SMALL.fullmatch(word[0]) else 'letter' if _LETTER.fullmatch(word[0]) else ''
        if how and not (word[0] == 'i' and before not in _BEFORE):
            number = word[0] if how == 'letter' else _number(word[0].casefold())
            if number:
                found[index] = number, how, before if before in _KINDS else ''
    return words, found


def asks_by_number(question):
    """Whether it is worth looking for such a section; the documents are not needed for that."""
    return bool(_PLACE.search(fold(question))) or any(how == 'letter' or not kind for _, how, kind in _numbers(question)[1].values())


def section_named(hits, question, continuing=False):
    """The question with the section it means written as the document writes it, None when it names none of these ways."""
    placed = _placed(hits, question)
    return numbered_alone(hits, placed or question, continuing) or placed


def numbered_alone(hits, question, continuing=False):
    """The question with "phần", "mục", … in front of its numbers; None when they stand for something else.

    continuing: the turn before asked for a numbered section, so that "còn 3 thì sao" may ask for the next one.
    """
    words, found = _numbers(question)
    scope, rest = scoped_hits(question, hits, document_reference(section_text(question)))
    plain, left = [fold(word[0]) for word in words], set(rest.split())
    found = {index: one for index, one in found.items() if plain[index] in left}  # The 5 of "report 5" names the document.
    alone = [index for index, (_, how, kind) in found.items() if how == 'letter' or not kind]
    hows, kinds = {how for _, how, _ in found.values()}, [kind for _, _, kind in found.values() if kind]
    if not alone or len(hows) > 1 or kinds and hows == {'small'}:  # "Điều 3 và 4" is understood already.
        return None
    first, last, how = min(found), max(found), hows.pop()
    before, after = ([word for word in part if word in left] for part in (plain[:first], plain[last + 1:]))
    if (set(before) - _BEFORE or set(after) - _AFTER or {plain[index] for index in range(first, last) if index not in found} - {'va', 'voi', 'den', 'toi', *_KINDS}
            or plain[last + 1:] and plain[last + 1] not in _NEXT or plain[last + 1:last + 3] == ['noi', 'dung']):
        return None  # "Tóm tắt 2 tài liệu", "tóm tắt 5 nội dung chính".
    shown, told = bool(_SHOWING.search(' '.join(before))), ' '.join(after)
    if how == 'small' and (len({hit.document_id for hit in scope}) != 1 or _IS_FIGURE.match(told) or not (shown or continuing or _TOLD.match(told))):
        return None  # A figure by itself may be anything, and "tóm tắt 2" may mean both documents.
    if how == 'letter' and not (shown or continuing or kinds or told):
        return None
    labels = [path[-1] for _, path in sorted(_outline(scope), key=lambda key: len(key[1]))]
    result, moved = question, 0
    for index in alone:
        number, _, kind = found[index]
        if how == 'letter':
            names = {label[mark.end():].strip() for label in labels if (mark := _LETTERED.match(label)) and mark[1].upper() == number}
            if len(names) != 1:
                return None
            put = ('' if kind else 'phần ') + names.pop()
        else:
            headings = [(heading, bool(_ROMAN.match(label)) == (how == 'large')) for label in labels if (heading := _heading(label))]
            alike = [heading for heading, same in headings if same]
            # The document's own word. Where it numbers its sections and lacks this one, it is asked for all the same: there is none.
            own = (kinds[-1:] or [name for name, value in alike if value == number] or [name for name, _ in alike if len(alike) > 1]
                   or [None for _ in headings if len(headings) > 1])
            if not own:
                return None
            put = f"{_KINDS[own[0]] if own[0] else 'phần' if how == 'large' else 'mục'} {words[index][0]}"
        start, end = (position + moved for position in words[index].span())
        result = result[:start] + put + result[end:]
        moved += len(put) - (end - start)
    return result
