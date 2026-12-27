""""Điều 4 nói gì" is answered with the document's own Điều 4, complete and word for word.

The server knows where a numbered section starts and ends, so nothing is left for a model to choose: a small model
picks two sentences of five and the reader believes that is the whole article. Only a question that asks for the
section itself is answered here. "Theo Điều 4, mức phạt là bao nhiêu" asks for one fact and stays with the reader.
"""
from dataclasses import dataclass, replace
import re
import unicodedata

from app.core.errors import ErrorCode, ExecutionError
from app.core.vietnamese_policy import is_vietnamese_prose
from app.features.assistant.assistant_grounding import body
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.document_sections import SectionClarification, section_text
from app.features.knowledge.context_chunker import outline_label

_KINDS = {'phan': 'phần', 'chuong': 'chương', 'muc': 'mục', 'dieu': 'điều', 'bai': 'bài'}
_ENGLISH_KINDS = {'part': 'phan', 'chapter': 'chuong', 'section': 'muc', 'article': 'dieu', 'lesson': 'bai'}
_ALIKE = {'phan', 'muc', 'dieu', 'bai'}
_ORDER = ('phan', 'chuong', 'muc', 'bai', 'dieu')
_WRITTEN = re.compile(r'\b(ph[^\W\d]n|ch[^\W\d]{2}ng|m[^\W\d]c|[dđ]i[^\W\d]u|b[^\W\d]i|kho[^\W\d]n|[dđ]i[^\W\d]m)(?=\s*\d)', re.I)
_ACCENTED = {*_KINDS.values(), 'khoản', 'điểm'}
_ARABIC = re.compile(r'\d+(?:\.\d+)*[a-z]?')
_ROMAN = re.compile(r'(?=[ivxlcdm])(?:x[cl]|l?x{0,3})(?:i[xv]|v?i{0,3})')
_VALUES = {'i': 1, 'v': 5, 'x': 10, 'l': 50, 'c': 100}
# What is left of a question that only asks to see a section.
_ASKING = set(
    'noi gi quy dinh ghi ve nhung cai van de co la noi dung cho toi minh em anh chi biet xem doc trich dan nguyen van '
    'day du toan bo ca thi sao the nao nhu trong o cua theo tai lieu ban file tep nay do hay giup voi duoc bao gom '
    'neu viet con vay a nhe ra cu chi tiet cac hoi muon can hien liet ke dau dua ra gom khong thuoc tren di ma tiep tuc nua lai'.split())
# "3.1", "mã 3.1": a section number that stands without the word "mục". Figures ("1.448") have three digits behind the point.
_BARE = re.compile(r'(?<![\w.])(?<!phan )(?<!chuong )(?<!muc )(?<!dieu )(?<!bai )(?<!khoan )(?:ma (?:so )?|so )?(\d{1,2}(?:\.\d{1,2}){1,3})(?![\w.])')
_CORRECTED = re.compile(r'\b(?:chu )?khong phai (?:la )?(?:(?:phan|chuong|muc|dieu|bai|ma|so) )*(?:\d+(?:\.\d+)*|[ivx]+)\b')
# "Bạn nói được 3.3 mà sao không nói được 3.1": what is asked for comes behind the complaint.
_COMPLAINT = re.compile(r'^.*\b(?:sao|tai sao|vi sao) (?:\w+ ){0,3}?(?:khong|chua) (?:the )?(?:\w+ ){1,3}?duoc (?=.*\d)')
_BLAMED = re.compile(r'(?<=\d) (?:(?:ma|nhung|sao|thi) )*(?:(?:ban|tro ly|no) (?:lai |da )?(?:tra loi|noi|dua|hien|doc)\b.*|(?:lai |ban )?(?:khong|chua) (?:the )?(?:tra loi|noi|doc|hien|xem|neu|tim)(?: (?:ra|gi))?(?: duoc)?(?: vay| the)?$)')
_IN_VIETNAMESE = re.compile(r'\b(?:va |roi )?(?:hay |nho )?(?:(?:tra loi|noi|viet|dich|giai thich)(?: lai)? )?(?:cho )?(?:(?:toi|minh|em) )?(?:bang|sang) (?:tieng )?viet\b')
# "Tóm tắt điều 6": a short article is shown whole, since a summary of three clauses only risks losing one.
_SHORTENING = set('tom tat giai thich tong hop khai quat ngan gon y chinh'.split())
_SHORT_CHARS = 1200
_DOCUMENT_TYPES = set('quy che noi dieu le hop dong dinh the trinh luat so tay thoa thuan huong dan'.split())
_THIS_DOCUMENT = re.compile(r'\b(?:tai lieu|van ban|tep|file) nay\b')
_REFERRING = re.compile(r'\w+\s+\w+,?\s+(?:của|này|quy định|nêu|trên|và|thì|hoặc|được|đã|có|là|nói)\b')
_NOTICE_CHARS = 420
_FOREIGN_CHARS = 2600  # Translated line by line: about five seconds for each thousand characters.
_LONG_LABEL = 90
OUTLINED = '(Phần này dài. Bạn hỏi tiếp từng mục để xem nội dung.)'


@dataclass(frozen=True)
class SectionQuestion:
    # Each entry is one place: (('chuong', '2'), ('dieu', '3')) is Điều 3 of Chương 2.
    places: tuple[tuple[tuple[str, str], ...], ...]
    clause: str | None
    point: str | None
    about: frozenset[str]
    shortened: bool = False
    roman: bool = False  # "Phần II", not "phần 2".
    bare: bool = False  # The number alone, which may turn out to be no section.


@dataclass(frozen=True)
class _Section:
    title: str
    label: str
    above: tuple[str, ...]
    hits: tuple
    depth: int


def _number(text):
    """The same number however it is written: "II" and "2"."""
    if _ARABIC.fullmatch(text):
        return text
    if not text or not _ROMAN.fullmatch(text):
        return None
    values = [_VALUES[letter] for letter in text]
    return str(sum(-value if value < following else value for value, following in zip(values, [*values[1:], 0])))


def _other_words(question):
    """"Mức 4", "bãi 4" and "điểm 4" read like "mục 4", "bài 4" once the accents are gone."""
    return any(not word.isascii() and word not in _ACCENTED
               for word in (match[1].casefold() for match in _WRITTEN.finditer(unicodedata.normalize('NFC', question))))


def section_question(question):
    """The sections a question asks to see, with the words that may name a document or a heading."""
    if _other_words(question):
        return None
    text = re.sub(r'\b(phan|chuong|muc|dieu|bai|khoan|diem) ?(?:(?:so|thu|ma) )?(?=\d)', r'\1 ', document_reference(section_text(question)))
    corrected = ' '.join(_CORRECTED.sub(' ', text).split())
    text = _IN_VIETNAMESE.sub(' ', _BLAMED.sub('', _COMPLAINT.sub('', corrected if re.search(r'\d', corrected) else text)))
    named, text = text, text if re.search(r'\b(?:khoan|diem) \w', text) else _BARE.sub(r'muc \1', text)
    tokens = text.split()
    places, current, rest = [], [], []
    clause = point = None
    joined, index = False, 0
    while index < len(tokens):
        token, following = tokens[index], tokens[index + 1] if index + 1 < len(tokens) else ''
        index += 1
        if token == 'khoan' and _ARABIC.fullmatch(following):
            if clause:
                return None
            clause, index = following, index + 1
        elif token == 'diem' and re.fullmatch(r'[a-z]', following):
            if point:
                return None
            point, index = following, index + 1
        elif token in _KINDS and _number(following):
            number, index = _number(following), index + 1
            if joined or any(kind == token for kind, _ in current):
                places.append(tuple(current))
                current = []
            current.append((token, number))
            joined = False
            # "Điều 6 và 7", "điều 6, 7 và 8", "điều 3 đến 5", "từ điều 3 đến điều 5".
            while index < len(tokens):
                step = 1 if tokens[index] in {'va', 'den', 'toi', 'voi'} else 0
                ahead = index + step + (1 if step and tokens[index + step:index + step + 1] == [token] else 0)
                large = _ROMAN.fullmatch(tokens[index - 1]) and ahead < len(tokens) and tokens[ahead] and _ROMAN.fullmatch(tokens[ahead])  # "Phần I đến phần III".
                if ahead >= len(tokens) or not (large and step or _ARABIC.fullmatch(tokens[ahead])) or (
                        not step and int(re.match(r'\d+', tokens[ahead])[0]) > 200):
                    break
                last = _number(tokens[ahead])
                if tokens[index] in {'den', 'toi'}:
                    (above, dot, low), (same, _, high) = number.rpartition('.'), last.rpartition('.')
                    if above != same or not (low.isdigit() and high.isdigit() and int(low) < int(high) <= int(low) + 12):
                        return None
                    wanted = [f'{above}{dot}{value}' for value in range(int(low) + 1, int(high) + 1)]
                else:
                    wanted = [last]
                for value in wanted:
                    places.append(tuple(current))
                    current = [*current[:-1], (token, value)]
                number, index = last, ahead + 1
        elif token == 'va':
            joined = bool(current)
        else:
            if token not in _ASKING and token != 'tu':
                rest.append(token)
    if current:
        places.append(tuple(current))
    if not places or (clause or point) and len(places) > 1:
        return None
    if point == 'd' and re.search(r'điểm\s+đ\b', unicodedata.normalize('NFC', question), re.I):
        point = 'đ'
    # "Điều 3 Chương 2" and "Chương 2, Điều 3" are the same place; the smaller unit comes last.
    places = [tuple(sorted(place, key=lambda item: _ORDER.index(item[0]))) for place in places]
    shortened = {'tom', 'tat'} <= set(rest) or {'giai', 'thich'} <= set(rest) or {'y', 'chinh'} <= set(rest)
    about = frozenset(rest) - (_SHORTENING if shortened else set())
    return SectionQuestion(tuple(dict.fromkeys(places)), clause, point, about, shortened,
                           bool(re.search(r'\b(?:phan|chuong|muc) (?!i nhe\b)[ivx]+\b', text)), named != text)


_DOCUMENT_NUMBER = re.compile(r'\b(report|bao cao|tai lieu|van ban|file|tep) (?:so )?(\d{1,3})\b')


def document_reference(text):
    """"Phần 2 của report 1": the 1 belongs to the name of the document, which files write as "Report1"."""
    return ' '.join(_DOCUMENT_NUMBER.sub(lambda match: match[1].replace(' ', '') + match[2], text).split())


def scoped_hits(question, hits, rest):
    """The passages of the document a question names ("report 1"), and the question without that name."""
    titles = {hit.document_id: f" {document_reference(section_text(hit.title or ''))} " for hit in hits}
    chosen = set(titles)
    for word in re.findall(r'\b(?:report|baocao|tailieu|vanban|file|tep)\d+\b', rest):
        # The files of a member need not carry the number: "report 1" is then the only document there is.
        chosen = {document for document in chosen if f' {word} ' in titles[document]} or (chosen if len(titles) == 1 else set())
        rest = rest.replace(word, ' ')
    for title in sorted({titles[document].strip() for document in chosen}, key=len, reverse=True):
        # A file called "Thuong" does not take the word out of "các hình thức khen thưởng".
        if title and (len(titles) > 1 or re.search(r'[ \d]', title)) and f' {title} ' in f' {rest} ':
            chosen, rest = {document for document in chosen if titles[document].strip() == title}, f' {rest} '.replace(f' {title} ', ' ')
    rest = re.sub(r'\b(?:report|tai lieu|bao cao|van ban|file|tep)\b', ' ', rest)
    return tuple(hit for hit in hits if hit.document_id in chosen), ' '.join(rest.split())


def caption(label):
    """"3.2 BNI Connect" is called "BNI Connect"."""
    return re.sub(r'^(?:(?:phần|chương|mục|điều|bài|chapter|section)\s+)?(?:\d+(?:\.\d+)*|[IVXLC]+)\s*[.):–-]?\s+', '', label, flags=re.I) or label


def _path(hit):
    """Heading labels of a passage as written, below the document title."""
    header = hit.content.split('\n', 1)[0]
    if not (header.startswith('[') and header.endswith(']')):
        return ()
    title, written = outline_label(hit.title), header[1:-1]
    if title:
        if not written.startswith(title + ' › '):
            return ()
        written = written[len(title) + 3:]
    return tuple(written.split(' › '))


def _heading(label):
    """(kind, or None for "4. Phạt" and "4 Methods"; number) of a heading."""
    tokens = section_text(label).split()
    if not tokens:
        return None
    tokens[0] = _ENGLISH_KINDS.get(tokens[0], tokens[0])
    if tokens[0] in _KINDS and len(tokens) > 1 and _number(tokens[1]):
        # "Điều 4 của Luật này quy định…" refers to an article; it does not open one.
        return None if _REFERRING.match(label) else (tokens[0], _number(tokens[1]))
    written = re.match(r'(\d+(?:\.\d+)+(?=\s)|\d+(?:\.\d+)*(?=[.)]\s)|[ivxlc]+(?=[.)]\s))', label, re.I) or re.match(r'(\d{1,2})(?=\s+[A-ZĐÀ-Ỹ])', label)
    return (None, _number(written[1].casefold())) if written and _number(written[1].casefold()) else None


def _outline(hits):
    """Every branch of every document, in reading order: {(document, path): passages}."""
    branches = {}
    for hit in hits:
        path = _path(hit)
        for depth in range(1, len(path) + 1):
            branches.setdefault((hit.document_id, path[:depth]), []).append(hit)
    return branches


def _named(branches, place, roman=False):
    """Branches a place names. The document's own word wins; "mục 4" may also be "4. Phạt" or, when no document has
    any mục, "Điều 4"."""
    kind, number = place[-1]
    found = {key: _heading(key[1][-1]) for key in branches}
    # "4. Quyền của chủ sạp" inside "Điều 9" is its clause 4, not section 4 of the document.
    found = {key: heading for key, heading in found.items() if heading and (heading[0] or not any(
        (upper := _heading(label)) and upper[0] in _ALIKE for label in key[1][:-1]))}
    kinds = {heading[0] for heading in found.values()}
    ranks = [{kind}]
    if kind == 'muc' or kind not in kinds:
        ranks.append({None})
    if kind not in kinds and kind in _ALIKE:
        ranks.append(_ALIKE)
    for rank in ranks:
        matches = [key for key, heading in found.items() if heading[0] in rank and heading[1] == number]
        if matches:
            # A report with "I., II." above "1., 2.": its parts are the Roman ones, its sections the others.
            large = [key for key in matches if re.match(r'[IVX]+[.)]', key[1][-1])]
            if large and len(large) < len(matches):
                matches = large if roman or kind in ('phan', 'chuong') else [key for key in matches if key not in large]
            elif roman and not large and found[matches[0]][0] is None:
                matches = []
            break
    else:
        # Only a document that numbers its sections this way can be said to lack one.
        return () if kinds & {kind, None, *(_ALIKE if kind in _ALIKE else ())} else None
    for upper_kind, upper_number in place[:-1]:
        matches = [key for key in matches if any(
            (heading := _heading(label)) and heading == (upper_kind, upper_number) for label in key[1][:-1])]
    # A heading inside a selected one is already part of it.
    return tuple(key for key in matches if not any(
        other[0] == key[0] and len(other[1]) < len(key[1]) and key[1][:len(other[1])] == other[1] for other in matches))


def _scope(question, hits, about):
    """The passages of the documents a question names, and the words still unexplained."""
    titles = {hit.document_id: document_reference(section_text(hit.title or '')) for hit in hits}
    # A title written in full decides between "Quy chế Sông Cầu" and "Quy định Sông Cầu".
    asked = f' {document_reference(section_text(question))} '
    if len(titles) == 1:
        about = about - {word for word in about if re.fullmatch(r'(?:report|baocao|tailieu|vanban|file|tep)\d*', word)} - {'bao', 'cao'}
    full = {title for title in titles.values() if title and f' {title} ' in asked}
    full = {title for title in full if not any(title != other and title in other for other in full)}
    if full:
        about = about - {word for title in full for word in title.split()}
    elif len(titles) == 1:
        about = about - _DOCUMENT_TYPES
    if about and (named := {title for title in full or titles.values() if about <= set(title.split())}):
        full, about = named, frozenset()
    return tuple(hit for hit in hits if not full or titles[hit.document_id] in full), about


def _find(hits, request):
    branches, about = _outline(hits), request.about
    chosen, missing = [], []
    for place in request.places:
        keys = _named(branches, place, request.roman)
        if keys is None:
            return None, missing
        if about:
            # "Mục 3 Giảm trừ nói gì": the words are the heading's own.
            keys = [key for key in keys if about <= set(section_text(key[1][-1]).split())]
            if not keys:
                return None, missing
        if not keys:
            missing.append(place[-1])
        chosen.extend(keys)
    sections = [_Section(branches[key][0].title or '', key[1][-1], key[1][:-1], tuple(branches[key]), len(key[1]))
                for key in dict.fromkeys(chosen)]
    return sections, missing


def _whole(hits, request):
    sections, missing = _find(hits, request)
    return [(section, _written(section)) for section in sections or () if not missing]


def _overlap(before, after):
    """Length of the text that a passage repeats from the end of the one before it."""
    for size in range(min(len(before), len(after), 400), 7, -1):
        if before.endswith(after[:size]):
            return size
    return 0


@dataclass(frozen=True)
class _Text:
    value: str
    # (start, end, passage, offset in the passage) for every stretch copied from the document.
    spans: tuple


def _written(section):
    """The section as one text: sub-headings on their own lines, repeated ends of passages removed."""
    value, spans = '', []
    previous_path, previous = _path(section.hits[0])[:section.depth], ''
    for hit in section.hits:
        path, content = _path(hit), hit.content
        text = body(content)
        offset = content.rfind(text) if text else 0
        if path != previous_path:
            shared = 0
            while shared < min(len(path), len(previous_path)) and path[shared] == previous_path[shared]:
                shared += 1
            for label in path[max(shared, section.depth):]:
                # A one-line article, or a long heading kept in full, opens its own text.
                if not text.startswith(label):
                    value += ('\n' if value else '') + label
            previous = ''
        skip = _overlap(previous, text) if previous else 0
        fresh = text[skip:]
        if fresh:
            if value and not skip:
                split = previous and previous[-1] not in '.!?;:|' and fresh[0].islower() and not re.match(r'[a-zđ][.)]\s', fresh)  # "c) …" is a new line.
                value += ' ' if split else '\n'
            spans.append((len(value), len(value) + len(fresh), hit, offset + skip))
            value += fresh
        previous_path, previous = path, text
    return _Text(value, tuple(spans))


def _numbered(hits, place):
    """Whether a line of the documents opens the section with this number, as a heading or within the text."""
    opening = re.compile(rf'(?:(?:{"|".join((*_KINDS, *_KINDS.values()))})\s+)?{re.escape(place[-1][1])}[.)]?\s+[^\W\d]', re.I)
    return any(opening.match(line) for hit in hits for line in (*_path(hit), *body(hit.content).splitlines()))


def _opening(kind):
    """A line that opens a section of this kind or a larger one: "Điều 5.", "== Chương II:". A quotation does not."""
    names = '|'.join(word for name in _ORDER[:_ORDER.index(kind) + 1] for word in (_KINDS[name], name))
    return re.compile(rf'[^\w“"\']*({names})\s+(\d+[a-zđ]?|[ivxlc]+)\s*(?:[.:)–-]|$)', re.I)


def _inside_text(hits, place):
    """A numbered article the outline does not list, such as "=== Điều 5. Phí ===". It ends where the next one opens
    or its chapter ends."""
    kind, number = place[-1]
    groups = {}
    for hit in hits:
        groups.setdefault((hit.document_id, _path(hit)), []).append(hit)
    opening = _opening(kind)
    for (_, path), group in groups.items():
        if any((heading := _heading(label)) is None or heading != upper for upper, label in zip(place[:-1], path)):
            continue
        text = _written(_Section(group[0].title or '', '', (), tuple(group), len(path)))
        position, begin, label = 0, None, ''
        for line in [*text.value.splitlines(keepends=True), None]:
            mark = opening.match(line) if line else None
            if begin is not None and (mark or line is None):
                yield _Section(group[0].title or '', label, path, tuple(group), len(path)), _sliced(text, begin, position)
                begin = None
            if mark and mark[1].casefold() in (kind, _KINDS[kind]) and _number(mark[2].casefold()) == number:
                begin = position
                label = f'{_said(kind, mark[2])}'
            position += len(line or '')


def _sliced(text, begin, end):
    return _Text(text.value[begin:end], tuple((max(first, begin) - begin, min(last, end) - begin, hit, offset + max(0, begin - first))
                                              for first, last, hit, offset in text.spans if first < end and last > begin))


_INNER_NUMBER = re.compile(r'(\d{1,2}(?:\.\d{1,2}){1,3})[.)]?\s+[^\W\d]')
_POINT = re.compile(r'(?:[•▪●○◦*+–-]|\d{1,2}[.)]|[a-zđ][.)])\s+\S')


def inner_sections(hits):
    """[(section, its text)] for headings the outline does not list: "5.1 Unit Test" within "5. Test Reports", and "Load testing"
    above its points, when the text has several such lines."""
    groups, found = {}, []
    for hit in hits:
        groups.setdefault((hit.document_id, _path(hit)), []).append(hit)
    for (_, path), group in groups.items():
        text = _written(_Section(group[0].title or '', '', (), tuple(group), len(path)))
        lines, position = [], 0
        for line in text.value.splitlines(keepends=True):
            if line.strip():
                lines.append((position, line.strip()))
            position += len(line)
        numbered, named = [], []
        for (start, line), (_, following) in zip(lines, [*lines[1:], (0, '')]):
            if len(line) > _LONG_LABEL or ' | ' in line or line[-1] in '.;:,!?' or _POINT.match(line) and not _INNER_NUMBER.match(line):
                continue
            if number := _INNER_NUMBER.match(line):
                numbered.append((start, line, number[1].count('.')))
            elif _POINT.match(following) and line[0].isupper() and len(line.split()) <= 8:
                named.append((start, line, 9))
        marks = sorted([*numbered, *(named if len(named) > 1 else ())])
        for index, (start, label, depth) in enumerate(marks):
            end = next((mark[0] for mark in marks[index + 1:] if mark[2] <= depth), position)
            if text.value[start:end].strip() == label:  # A line of the table of contents.
                continue
            above = next((mark[1] for mark in reversed(marks[:index]) if mark[2] < depth), None)
            found.append((_Section(group[0].title or '', label, (*path, *((above,) if above else ())), tuple(group), len(path)), _sliced(text, start, end)))
    return found


def _numbered_lines(text, start, end, wanted, numbering):
    """(range of the line numbered as wanted, up to the next line numbered the same way; whether any line is)."""
    begin, position, numbered = None, start, False
    for line in text[start:end].splitlines(keepends=True):
        if mark := re.match(numbering, line, re.I):
            numbered = True
            if begin is not None:
                return (begin, position), True
            if mark[1].casefold() == wanted:
                begin = position
        position += len(line)
    return (begin, end) if begin is not None else None, numbered


def _range(text, request):
    """The clause the question names; the whole section when it numbers no clauses; None when it lacks this one."""
    span = 0, len(text)
    steps = []
    if request.clause:
        steps.append((request.clause, rf'(\d+(?:\.\d+){{0,{request.clause.count(".")}}}[a-zđ]?)[.)]\s'))
    if request.point:
        steps.append((request.point, r'([a-zđ])[.)]\s'))
    for wanted, numbering in steps:
        found, numbered = _numbered_lines(text, *span, wanted, numbering)
        if found is None:
            return None if numbered or '.' in wanted else span
        span = found
    return span


def _cut(text, start, end, room):
    """As much as fits, ending with a line or a sentence."""
    if end - start <= room:
        return end
    window = text[start:start + room]
    for mark in ('\n', '. ', '; ', ' '):
        position = window.rfind(mark)
        if position >= room // 2:
            return start + position + (1 if mark != '\n' else 0)
    return start + room


_TICKS = frozenset('x ✓ ✔ ☑ ●'.split())


def _display(text):
    """Drop a table's lines of column names when each row below repeats them, and tell which columns of a row are ticked."""
    lines = [line.strip() for line in text.splitlines() if line.strip()]
    kept, below = [], set()
    for line in reversed(lines):
        cells = [cell.partition(': ')[::2] for cell in line.split(' | ')]
        if len(cells) > 1 and ': ' in line:
            below = {part for name, _ in cells for part in (name, *name.split(' / '))}
            ticked = [name.split(' / ')[-1] for name, value in cells[1:] if value.casefold() in _TICKS]
            if ticked and all(value.casefold() in _TICKS or value in ('', '[trống]') for _, value in cells[1:]):
                line = f'{cells[0][1]}: {", ".join(ticked)}'
            kept.append('- ' + line)
            continue
        if len(cells) > 1 and all(name in below for name, _ in cells):
            continue
        below = set()
        kept.append(line)
    return '\n'.join(reversed(kept))


def _vietnamese(text):
    words = re.findall(r'[^\W\d_]+', unicodedata.normalize('NFC', text).casefold())
    marked = sum(any(char == 'đ' or len(unicodedata.normalize('NFD', char)) > 1 for char in word) for word in words)
    return bool(words) and (marked >= len(words) * 0.3 or is_vietnamese_prose(text))


def _quotes(text, start, end):
    result = []
    for first, last, hit, offset in text.spans:
        low, high = max(first, start), min(last, end)
        if low < high and (quote := hit.content[offset + low - first:offset + high - first].strip()):
            result.append(EvidenceQuote(hit, quote))
    return result


def _said(kind, number):
    return f'{_KINDS[kind].capitalize()} {number}'


def _lead(section, request, title, whole, repeated):
    label = section.label.replace('“', '').replace('”', '')
    if len(label) >= _LONG_LABEL:
        # The outline keeps only the start of a long heading; its full line opens the text.
        label = label.rsplit(' ', 1)[0] + '…'
    name = f'“{label}”'
    if request.clause and not whole:
        name += f', khoản {request.clause}' if '.' not in request.clause else f', mục {request.clause}'
    if request.point and not whole:
        name += f', điểm {request.point}'
    kind, number = request.places[0][-1]
    written = (_heading(section.label) or (None,))[0]
    if len(request.places) == 1 and number and written and written != kind:
        return f'{title or "Tài liệu"} không có {_said(kind, number)}, chỉ có {name}'
    if repeated and whole and not request.clause:
        # A one-line article is its own heading.
        return f'Theo {title or "tài liệu"}'
    if request.shortened:
        name += ' (ngắn nên ghi đủ)'
    if request.clause and whole:
        name += ' (không đánh số khoản)'
    return f'Theo {title or "tài liệu"}, {name}'


def read_numbered_sections(question, hits, *, maximum, max_citations, chosen=()):
    """(sections, quotes, passages, partial) for a question that asks to see numbered sections, else None.

    chosen: [(section, its text)] when it is known already which ones the question means.
    """
    if not hits:
        return None
    request, several = None if chosen else section_question(question), len({hit.document_id for hit in hits}) > 1
    if chosen:
        sections, missing = [section for section, _ in chosen], []
        request = SectionQuestion(((('muc', ''),),), None, None, frozenset())
    elif request:
        hits, about = _scope(question, hits, request.about)
        request = replace(request, about=about)
        sections, missing = _find(hits, request)
        if request.bare and (request.about or not all(_numbered(hits, place) for place in request.places)):
            return None  # "3.5 là gì" may ask for a figure or a version.
    else:
        sections, missing = _titled(question, hits), []
        if not sections:
            return None
        request = SectionQuestion(((('muc', ''),),), None, None, frozenset())
    kind, number = request.places[0][-1]
    if not sections and len(request.places) == 1 and '.' in number and not request.clause:
        # "4.2. …" is a heading in one document and a sentence of "4. …" in another.
        inner = replace(request, places=((*request.places[0][:-1], (kind, number.split('.')[0])),), clause=number)
        outer, _ = _find(hits, inner)
        if outer and any(_range(_written(section).value, inner) for section in outer):
            sections, request, missing = outer, inner, []
    written = [text for _, text in chosen] or None
    if (not sections or missing) and '.' in ''.join(place[-1][1] for place in request.places) and not request.about:
        # "5.1 và 5.2" where "5." is the heading and these two stand in its text.
        inner = inner_sections(hits)
        each = [_whole(hits, replace(request, places=(place,))) or [
            one for one in inner if (number := _INNER_NUMBER.match(one[0].label)) and number[1] == place[-1][1]] for place in request.places]
        if all(len(found) == 1 for found in each):
            sections, written, missing = [found[0][0] for found in each], [found[0][1] for found in each], []
    if not sections and len(request.places) == 1:
        inside = tuple(_inside_text(hits, request.places[0]))
        if inside and not request.about:
            sections, written = [section for section, _ in inside], [text for _, text in inside]
            missing = []
    if sections is None and not request.about and any(
            _opening(kind).match(line) for hit in hits for line in body(hit.content).splitlines()):
        sections = []
    if sections is None:
        return None
    if not sections or missing:
        # "Điều 7 và Điều 99": half an answer would hide that one of them does not exist.
        raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
    documents = {section.hits[0].document_id for section in sections}
    texts = written or [_written(section) for section in sections]
    foreign = [not _vietnamese(text.value) for text in texts]
    if any(foreign) and (len(texts) > 3 or not all(_path(section.hits[0]) for section in sections)):
        return None
    ranges = [_range(text.value, request) for text in texts]
    found = [(section, text, span) for section, text, span in zip(sections, texts, ranges) if span]
    if not found:
        raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
    if request.shortened and not any(foreign) and sum(end - start for _, _, (start, end) in found) > _SHORT_CHARS:
        return None
    room = maximum - _NOTICE_CHARS - 200 * len(found)
    if any(foreign):
        room = min(room, _FOREIGN_CHARS)
    total = sum(end - start for _, _, (start, end) in found)
    if len(documents) > 1 and _THIS_DOCUMENT.search(section_text(question)) or total > room and len(found) > max(3, len(request.places)):
        raise SectionClarification
    partial = False
    result, quotes = [], []
    left, share = len(found), room
    for section, text, (start, end) in sorted(found, key=lambda item: item[2][1] - item[2][0]):
        # Short sections leave their unused room to the long ones.
        stop = _cut(text.value, start, end, share // left)
        taken = _quotes(text, start, stop)
        allowed = max(1, (max_citations - len(quotes)) // left)
        if len(taken) > allowed:
            taken = taken[:allowed]
            stop = next(last for _, last, hit, _ in reversed(text.spans) if hit is taken[-1].hit and last <= stop)
        share, left = share - (stop - start), left - 1
        shown = _display(text.value[start:stop])
        title = section.title.replace('“', '').replace('”', '')
        title = title if len(title) <= 76 else title[:75].rstrip() + '…'
        lead = _lead(section, request, f'“{title}”' if several else '', (start, end) == (0, len(text.value)),
                     shown.startswith(section.label))
        twins = [other for other, _, _ in found if other.label == section.label and other is not section
                 and other.hits[0].document_id == section.hits[0].document_id]
        if twins and section.above:
            lead += f' ({section.above[-1]})'
        content = f'{lead}:\n{shown}'
        inner = []
        if stop < end and foreign[sections.index(section)] and not request.clause:
            inner = branch_lines(section) or [f'- {one.label}' for one, _ in inner_sections(section.hits) if one.above[-1:] == (section.label,)]
        if inner:
            # Half of a long part in translation tells less than what it is made of.
            partial = True
            content = f'{lead} gồm các mục sau:\n' + '\n'.join(inner) + f'\n{OUTLINED}'
        elif stop < end:
            partial = True
            later = [line for line in _labels(section) if text.value.find('\n' + line, stop) >= 0]
            content += '\n(Phần này dài nên trên đây chỉ là đoạn đầu.'
            if later:
                content += ' Các mục còn lại: ' + '; '.join(later[:4]) + ('; …' if len(later) > 4 else '') + '.'
            content += ' Bạn hỏi tiếp từng mục hoặc từng nội dung để xem đủ.)'
        first = len(quotes) + 1
        quotes.extend(taken)
        result.append((sections.index(section), dict(text=content, sources=list(range(first, len(quotes) + 1)))))
    ordered = [row for _, row in sorted(result, key=lambda item: item[0])]
    passages = tuple({hit.chunk_id: hit for section, _, _ in found for hit in section.hits}.values())
    return ordered, tuple(quotes), passages, partial


def branch_lines(section):
    from app.features.assistant.document_outline import branch_outline
    return branch_outline(list(dict.fromkeys(_path(hit) for hit in section.hits)), section.depth)


_NAMED_PART = re.compile(r'\b(?:phan|muc|chuong|section|chapter)\b')
_SHOWS = re.compile(r'\b(?:noi (?:ve )?(?:gi|dieu gi|cai gi)|co (?:nhung )?gi|viet (?:ve )?gi|noi dung|gom (?:nhung )?gi|tom tat|quy dinh gi|ghi gi)\b')


def _titled(question, hits):
    """Sections asked for by their heading: "phần Project Team có gì", "tóm tắt mục Product Background"."""
    asked = f' {document_reference(section_text(question))} '
    branches, found = _outline(hits), {}
    for key in branches:
        name = section_text(caption(key[1][-1]))
        if name and f' {name} ' in asked:
            rest = asked.replace(f' {name} ', ' ', 1)
            # Without "phần" or "mục" a heading in Vietnamese may just be the subject of the question.
            named = _NAMED_PART.search(rest) or len(name.split()) > 1 and not _vietnamese(caption(key[1][-1]))
            if not named or not (_SHOWS.search(rest) or _NAMED_PART.search(rest)):
                continue
            _, rest = scoped_hits(question, hits, rest)
            if not set(rest.split()) - _ASKING - _SHORTENING - {'phan', 'muc', 'chuong', 'section', 'chapter', 'bao', 'nhieu'}:
                found[key] = len(name)
    longest = max(found.values(), default=0)
    keys = [key for key, size in found.items() if size == longest]
    keys = [key for key in keys if not any(other != key and other[0] == key[0] and key[1][:len(other[1])] == other[1] for other in keys)]
    if len({key[0] for key in keys}) < len(keys):
        raise SectionClarification  # Two sections of one document carry this name.
    return [_Section(branches[key][0].title or '', key[1][-1], key[1][:-1], tuple(branches[key]), len(key[1])) for key in keys][:3]


def _labels(section):
    return list(dict.fromkeys(label for hit in section.hits for label in _path(hit)[section.depth:section.depth + 1]))
