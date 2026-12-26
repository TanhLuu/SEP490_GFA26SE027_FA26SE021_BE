"""Everything of a list: "liệt kê tất cả tính năng", "nêu từng hạn chế", "có bao nhiêu giới hạn", "FE-01 đến FE-05".

A long list is cut into several passages. A small model reads some of them, names three points of sixteen and counts what it saw.
Here the server finds the list by its title, takes every point and does the counting; a model at most translates. The question is
taken apart into what it wants listed and which points of it, so "nêu từng", "kể tên" and "tất cả" mean the same. A word that the
title of no list explains leaves the question to the reader.
"""
from dataclasses import dataclass
import re
import unicodedata

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.document_sections import section_text
from app.features.assistant.numbered_sections import _Section, _outline, _path, _quotes, _written, caption, document_reference, scoped_hits
from app.features.assistant.table_evidence import fold

_MAX_CHARS, _MAX_FOREIGN, _MAX_QUOTES, _MAX_ITEMS = 3300, 2300, 28, 60

_CODE = re.compile(r'(?P<code>[A-ZĐ]{1,6}[-_ ]?\d{1,3})\s*[:.)–-]\s+(?=\S)')
_MARKS = (('code', _CODE), ('bullet', re.compile(r'[•▪●○◦*+–-]\s+(?=\S)')), ('number', re.compile(r'(?:\d{1,2}[.)]|\(\d{1,2}\)|\d{1,2}(?:\.\d{1,2}){1,3}[.)]?)\s+(?=\S)')),
          ('letter', re.compile(r'(?:[a-zđ][.)]|\([a-zđ]\))\s+(?=\S)')))

# One idea, however a question or a title words it, in Vietnamese or English.
_CONCEPTS = {name: re.compile(rf'\b(?:{words})\b') for name, words in dict(
    FEATURE='tinh nang|chuc nang|features?|functions?|functionalit(?:y|ies)|capabilit(?:y|ies)',
    LIMIT='gioi han|han che|limitations?|limits?|constraints?|rang buoc',
    EXCLUDED='loai tru|ngoai pham vi|khong bao gom|exclusions?|out of scope',
    CHANGE='(?:lich su |lan )*(?:thay doi|chinh sua|sua doi|cap nhat|sua)|(?:lich su|cac) phien ban|record of changes?|changes?|change (?:log|history)|revisions?(?: history)?|version history',
    GOAL='muc tieu|muc dich|objectives?|goals?|purposes?',
    RISK='rui ro|risks?', REQUIREMENT='yeu cau|requirements?', TOOL='cong cu|tools?', TECHNOLOGY='cong nghe|technolog(?:y|ies)|tech stack',
    EXISTING='(?:he thong|ung dung|san pham|nen tang|giai phap|phan mem) (?:hien co|tuong tu|(?:duoc )?tham khao|da co|san co)|(?:existing|similar|related) (?:systems?|products?|solutions?|applications?|platforms?)',
    REFERENCE='tai lieu tham khao|nguon tham khao|references?|bibliography', TERM='thuat ngu|tu viet tat|dinh nghia|glossary|definitions?|acronyms?|abbreviations?|terms',
    USECASE='ca su dung|truong hop su dung|use cases?', RULE='quy tac nghiep vu|business rules?', ACTOR='tac nhan|actors?|(?:user|system) (?:roles?|types?|groups?|classes)|roles? and permissions?|(?:cac )?vai tro (?:trong |cua )?(?:he thong|ung dung|phan mem|nguoi dung)|(?:nhom|loai|kieu|doi tuong) nguoi dung|doi tuong su dung',
    DELIVERABLE='san pham ban giao|deliverables?', SCHEDULE='lich trinh|ke hoach thuc hien|tien do|schedule|timeline|milestones?|moc thoi gian',
    RESPONSIBILITY='trach nhiem|responsibilit(?:y|ies)', ASSUMPTION='gia dinh|gia thiet|assumptions?', BENEFIT='loi ich|benefits?',
    INFORMATION='thong tin|information', SCOPE='pham vi|scope', PROJECT='du an|de tai|do an|project').items()}
_PROS, _CONS = 'uu diem|diem manh|mat manh|pros|advantages?|strengths?', 'nhuoc diem|diem yeu|mat yeu|cons|disadvantages?|weakness(?:es)?'

_WANTS = re.compile(r'\b(?:liet ke|danh sach|ke(?: ten| ra| het)?|neu|trinh bay|dua ra|chi ra|tat ca|toan bo|day du|tung|lan luot|bao gom|gom|(?:co|nhung|cac|may|moi)\b.*\b(?:nao|gi)|nhung|cac|list|bao nhieu|may|la gi|lam duoc|duoc lam)\b')
_NAMES = re.compile(r'\b(?:liet ke|ke(?: ten| ra)?|danh sach|ten|list|(?:nhung|cac) .*\b(?:nao|gi))\b')  # What they are called, not what is said about each.
_COUNTS = re.compile(r'\b(?:(?:co |gom |tong cong |tong )*(?:bao nhieu|may)(?= \w)|so luong|tong so|dem(?: so)?|(?:sua|thay doi|cap nhat|chinh sua)(?: doi)? (?:may|bao nhieu) lan)\b')
_ASKING = frozenset(
    'liet ke danh sach loai neu ten ra het trinh bay dua chi tat ca toan bo day du tung lan luot bao gom nhung cac may nao gi la list nhieu so luong tong cong dem '
    'cho toi minh em anh chi ban biet xin hay giup voi vui long muon can xem hoi di a nhe nhi oi thi vay the mot moi cai y muc diem dong phan trong cua o theo tai lieu bao cao '
    'van ban file nay do day duoc co ro cu nhu sau va ve hien dang report noi khong con sao all the what are is of every each how many please show me there'.split())
_BESIDES = frozenset('chinh quan trong co ban noi bat du an de tai he thong ung dung phan mem nen tang san pham nhom doi chung cua hien tai major main key'.split())
_BELOW = frozenset('noi dung sau day nhu duoi quy dinh following below as follows include includes including these'.split())
_UNLISTED = re.compile(r'\b(?:vi sao|tai sao|the nao|nhu nao|khi nao|bao lau|o dau|bao gio|tom tat|so sanh|khac nhau|giong nhau|neu (?:khong|toi|bi|co)|la bao nhieu|(?<!co )(?<!gom )(?<!cong )bao nhieu$|bao nhieu (?:tien|ngay|nam|thang|phan tram|dong|gio))\b')
_ABLE = re.compile(r'\b(?:lam (?:duoc|gi)|duoc (?:lam|phep)|co the(?: lam)?|quyen(?: han)?|chuc nang|tinh nang|nhiem vu|vai tro|viec)\b')


@dataclass(frozen=True)
class _Item:
    start: int
    end: int
    text: str  # Without its mark.
    code: str = ''


@dataclass(frozen=True)
class _List:
    kind: str
    titles: tuple[str, ...]  # The line that introduces it, then its heading.
    items: tuple[_Item, ...]
    text: object
    above: tuple[str, ...]
    hits: tuple


def _tidy(text):
    return ' '.join(text.replace('“', '"').replace('”', '"').split())


def _mark(line):
    for kind, pattern in _MARKS:
        if match := pattern.match(line):
            return kind, match
    if line.count(' | ') and all(': ' in cell or cell.endswith(':') for cell in line.split(' | ')):
        return 'row', re.match('', line)
    return None, None


def _openings(lines):
    """{line: name} of the short lines that each open a list of their own: "Hạng Đồng" and "Hạng Bạc" above their points."""
    written = [(index, line.strip()) for index, line in enumerate(lines) if line.strip()]
    marked, found = [_mark(line)[0] for _, line in written], {}
    for at, (index, line) in enumerate(written):
        below = next((count for count, mark in enumerate(marked[at + 1:]) if not mark), len(written) - at - 1)
        if not marked[at] and below > 1 and marked[at + 1] != 'row' and ' | ' not in line and len(line.split()) <= 8 and line[0].isupper() and line[-1] not in '.;,!?':
            found[index] = line
    first = next((index for (index, _), mark in zip(written, marked) if mark), -1)
    return found if len(found) > 1 and min(found) < first else {}


def _lists_of(section, path):
    """The lists written in one section, below its heading; sub-headings end a list."""
    text = _written(section)
    found, items, kind, lead, before, position, named = [], [], None, '', '', 0, []

    def close():
        if len(items) > 1:
            found.append(_List(kind, tuple(filter(None, (lead if set(section_text(lead).split()) - _ASKING - _BESIDES - _BELOW else '', caption(path[-1]) if path else ''))), tuple(items), text, path, section.hits))
    lines = text.value.splitlines(keepends=True)
    openings = _openings(lines)
    for index, line in enumerate(lines):
        written = line.strip()
        begin = position + line.find(written)
        position += len(line)
        if not written:
            continue
        if index in openings:
            close()
            items, kind, before = [], None, written
            named.append((begin, written))
            continue
        found_kind, match = _mark(written)
        code = match['code'].upper() if found_kind == 'code' else ''
        family = re.sub(r'[\W\d_]+', '', code)
        if found_kind and items and (found_kind == kind and (kind != 'code' or family == re.sub(r'[\W\d_]+', '', items[0].code))):
            if not any(code and item.code == code for item in items):
                items.append(_Item(begin, begin + len(written), written[match.end():], code))
        elif found_kind and items and kind not in ('row',) and found_kind != 'row' and found_kind != 'code' and (kind != 'bullet' or found_kind != 'number'):
            last = items[-1]  # "a)" below "1.": part of that point.
            items[-1] = _Item(last.start, begin + len(written), f'{last.text}\n  {written}', last.code)
        elif found_kind:
            close()
            items, kind, lead = [_Item(begin, begin + len(written), written[match.end():], code)], found_kind, before if before.endswith(':') or named and before == named[-1][1] else ''
        elif items and kind != 'row' and (written[0].islower() or not written.endswith(':') and _goes_on(items[-1], kind, lines[index + 1:], text.value)):
            last = items[-1]
            items[-1] = _Item(last.start, begin + len(written), f"{last.text}{' ' if written[0].islower() else chr(10) + '  '}{written}", last.code)
        else:
            close()
            items, kind = [], None
        before = written
    close()
    if named:  # The names are a list as well: "có mấy hạng hội viên".
        ends = [max((item.end for one in found for item in one.items if begin < item.start < following), default=begin + len(name)) for (begin, name), (following, _) in zip(named, [*named[1:], (len(text.value) + 1, '')])]
        found.append(_List('named', (caption(path[-1]),) if path else (), tuple(_Item(begin, end, name.rstrip(': ')) for (begin, name), end in zip(named, ends)), text, path, section.hits))
    return found


def _goes_on(last, kind, following, text):
    """An unmarked line belongs to the point above it when the same list goes on below."""
    ahead = next((line.strip() for line in following if line.strip()), '')
    found, match = _mark(ahead)
    if found != kind:
        return False
    if kind == 'bullet':
        return ahead[0] == text[last.start]
    # The last figure of "3.1." counts the points.
    before, after = (re.match(r'\(?(?:\d{1,2}\.)*?(\d{1,2})(?=[.)]*\s)', part) for part in (text[last.start:last.start + 14], ahead[:14]))
    return bool(before and after) and int(after[1]) == int(before[1]) + 1


def _lists(hits):
    branches, lists = _outline(hits), []
    leaves = {}
    for hit in hits:
        leaves.setdefault((hit.document_id, _path(hit)), []).append(hit)
    for (_, path), rows in leaves.items():
        lists += _lists_of(_Section(rows[0].title or '', path[-1] if path else '', path[:-1], tuple(rows), len(path)), path)
    # "3. Existing Systems" with "3.1 LinkedIn" and "3.2 BNI Connect": the headings are the points.
    for (document, path), rows in branches.items():
        children = list(dict.fromkeys(below for hit in rows if len(below := _path(hit)[:len(path) + 1]) > len(path)))
        if len(children) > 1 and not any(item.above == path and item.hits[0].document_id == document for item in lists):
            first = {child: next(hit for hit in rows if _path(hit)[:len(child)] == child) for child in children}
            points = tuple(_Item(0, 0, child[-1]) for child in children)
            lists.append(_List('heading', (caption(path[-1]),), points, None, path, tuple(first.values())))
    return lists


def _ideas(text):
    """(ideas named, words left) of a question or a title without accents."""
    named = set()
    for name, pattern in _CONCEPTS.items():
        if pattern.search(text):
            named.add(name)
            text = pattern.sub(' ', text)
    return named, text


# How a document states an idea without a title for it: "nhằm nâng cao …", "KPI nghĩa là …", "(Nguồn: …)".
_STATED = {name: re.compile(pattern) for name, pattern in dict(
    GOAL=r'\b(?:nham|huong (?:toi|den)|aims? (?:to|at)|in order to|muc tieu|muc dich|(?:our|the|main|its) (?:goal|objective|purpose)s?)\b',
    TERM=r'\b(?:nghia la|duoc hieu la|viet tat|sau day goi|means?|refers? to|stands? for)\b|\("',
    REFERENCE=r'\b(?:nguon|source|sources|retrieved from|tham khao)\s*:|https?://', DELIVERABLE=r'\b(?:ban giao|deliver(?:s|ed)?)\b',
    RISK=r'\brui ro\b(?! ro)').items()}


def ideas_stated(content):
    """The ideas a passage names: in a title or another short line, before a colon, or in a sentence of its own."""
    found = set()
    for line in content.splitlines():
        plain = fold(line)
        short = len(plain.split()) <= 12
        for name, pattern in _CONCEPTS.items():
            if name not in found and ((match := pattern.search(plain)) and (
                    short or re.match(r'[^.;]{0,70}(?::|\b(?:la|gom|bao gom|are|is|include)\b)', plain[match.end():]))
                    or name in _STATED and _STATED[name].search(plain)):
                found.add(name)
    return found


def _spelled(text):
    return {word.casefold() for word in re.findall(r'\w+', unicodedata.normalize('NFC', text))}


def _fits(topic, title, question):
    """How many words of the title the topic leaves open; None when the title does not explain the topic."""
    ideas, rest = _ideas(topic)
    named, left = _ideas(section_text(title))
    known = set(left.split())
    # "Đánh giá", "đăng ký" and "hội viên" are made of words that also occur in the asking.
    core = [word for word in rest.split() if word in known or word not in _ASKING and word not in _BESIDES]
    if ideas - {'PROJECT'}:
        ideas, named = ideas - {'PROJECT'}, named - {'PROJECT'}
    # "Tên đề tài là gì" asks for one line, not for everything about the project.
    if not ideas <= named or not set(core) <= known or not ideas - {'PROJECT'} and len(core) < 2:
        return None
    if any(not word.isascii() for word in question):  # Typed with accents: "phí" is not "phi".
        typed, printed = {fold(word): word for word in question}, _spelled(title)
        if any(typed.get(word, word) not in printed for word in core):
            return None
    if len(core) > 1 and not ideas and not any(f'{first} {second}' in f' {left} ' for first, second in zip(core, core[1:])):
        return None
    return len(known - set(core) - _ASKING - _BESIDES) + 2 * len(named - ideas)


# ---- the points a question names by code ----
def _coded(question, lists):
    codes = {}
    for one in lists:
        for item in one.items:
            if item.code:
                codes.setdefault(re.sub(r'[\W\d_]+', '', item.code), []).append((int(re.search(r'\d+', item.code)[0]), one, item))
    asked = unicodedata.normalize('NFC', question)
    wanted, rest = [], asked
    for family in codes:
        pattern = re.compile(rf'(?<!\w){family}[-_ ]?(\d{{1,3}})((?:\s*(?:,|và|va|đến|den|tới|toi|–|-|&)\s*(?:{family}[-_ ]?)?\d{{1,3}}(?!\w))*)', re.I)
        for match in pattern.finditer(asked):
            numbers = [int(match[1])]
            for step, number in re.findall(r'(,|và|va|đến|den|tới|toi|–|-|&)\s*(?:[^\W\d_]+[-_ ]?)?(\d{1,3})', match[2], re.I):
                numbers += range(numbers[-1] + 1, int(number) + 1) if fold(step) in ('den', 'toi') or step in '–-' else [int(number)]
            wanted.append((family, numbers))
            rest = rest.replace(match[0], ' ', 1)
    if not wanted:
        return None
    topic = _ideas(section_text(rest))[1]
    if _UNLISTED.search(section_text(rest)) or set(topic.split()) - _ASKING - _BESIDES - {'tu', 'nghia', 'dung', 'quy', 'dinh', 'mo', 'ta', 'den'}:
        return None
    chosen = [(one, item) for family, numbers in wanted for number in dict.fromkeys(numbers) for at, one, item in codes[family] if at == number]
    if not chosen or len({item.code for _, item in chosen}) < len({(family, number) for family, numbers in wanted for number in numbers}):
        raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
    return chosen


# ---- which points of a list ----
def _asked_about(question, lists):
    """A name that picks points: "SA", "AI", "PayOS"."""
    names = [word for word in re.findall(r'\b[A-Z][A-Za-z]*[A-Z]\w*\b|\b[A-Z]{2,6}\b', question)] if not question.isupper() else []
    if re.search(r'\b(?:cac )?(?:doanh nghiep|cong ty)\b', section_text(question)):
        names.append('businesses')
    held = [name for name in dict.fromkeys(names) if any(re.search(rf'\b{name}\b', item.text, re.I) for one in lists for item in one.items)]
    return held if len(held) == 1 else []


def _product(hits):
    """What the document is about ("BizConnect"): the name it uses most, unless a section is about it ("3.1 LinkedIn")."""
    written = [word for hit in hits for word in re.findall(r'\b[A-Z][a-z]+[A-Z]\w*\b', hit.content.partition('\n')[2])]
    headed = {word for hit in hits for label in _path(hit) for word in label.split()}
    return max(sorted(set(written) - headed), key=written.count, default='')


def _clauses(item, name):
    """What the point says this party does: the clauses that open with its name."""
    parts = re.split(r'(?<=[.;])\s+|,? and (?=[A-Z]{2,4} )|, (?=and (?:SA|AA)\b)', item.text)
    opening = re.compile(rf'(?:[Aa]nd )?(?:\w+,? ){{0,2}}(?:{name})\b(?!\')', re.I)
    return [re.sub(r'^and ', '', part).strip(' ;') for part in parts if opening.match(part)]


# ---- "Pros: …" of every system ----
def _labelled(hits, question, text):
    wanted = [(name, words) for name, words in (('Ưu điểm', _PROS), ('Nhược điểm', _CONS)) if re.search(rf'\b(?:{words})\b', text)]
    if not wanted:
        return None
    rest = re.sub(rf'\b(?:{_PROS}|{_CONS})\b', ' ', text)
    documents = {}
    for hit in hits:
        for line in hit.content.splitlines()[1:]:
            label, colon, value = line.strip().lstrip('•-–*+ ').partition(':')
            name = next((name for name, words in wanted if re.fullmatch(words, section_text(label))), None)
            if colon and value.strip() and name and _path(hit):
                documents.setdefault(hit.document_id, {}).setdefault(_path(hit)[-1], {}).setdefault(line.strip(), hit)
    sections = []
    for places in documents.values():
        asked = {place for place in places if set(section_text(caption(place)).split()) & set(rest.split()) - _BESIDES - _ASKING}
        words = set(_ideas(rest)[1].split()) - {word for place in asked for word in section_text(caption(place)).split()}
        if words - _ASKING - _BESIDES - {'moi', 'nen', 'tang'}:
            continue
        lines, quotes = [], []
        for place, found in places.items():
            if place in asked or not asked:
                lines += [f'{_tidy(caption(place))}:'] * (len(asked or places) > 1)
                for line, hit in found.items():
                    lines.append('- ' + line.lstrip('•-–*+ '))
                    quotes.append(EvidenceQuote(hit, line))
        if quotes:
            what = ' và '.join(name.casefold() for name, _ in wanted)
            count = len(asked or places)
            whose = f'{count} hệ thống tài liệu nêu' if count > 1 else _tidy(caption(next(iter(asked or places))))
            sections.append((quotes[0].hit, f'{what.capitalize()} của {whose}:\n' + '\n'.join(lines), quotes[:_MAX_QUOTES]))
    return sections or None


def list_sections(hits, question):
    """Sections per document with every point of the list a question asks for; None leaves it to the reader."""
    text = document_reference(section_text(question))
    hits, topic = scoped_hits(question, hits, text)
    if not hits or len(text.split()) > 24:
        return None
    lists = _lists(hits)
    coded = _coded(question, lists)
    if coded:
        documents = {}
        for one, item in coded:
            documents.setdefault(one.hits[0].document_id, []).append((one, item))
        return [(rows[0][0].hits[0], '\n'.join(_line(item, item.text) for _, item in rows),
                 [quote for one, item in rows for quote in _quotes(one.text, item.start, item.end)][:_MAX_QUOTES]) for rows in documents.values()][:4]
    if not _WANTS.search(text) or _UNLISTED.search(text):
        return None
    if labelled := _labelled(hits, question, topic):
        return labelled
    product = _product(hits)
    names = [name for name in _asked_about(question, lists) if name != product or not re.search(rf'\b(?:cua|trong|cho|he thong|ung dung) {fold(name)}\b|^{fold(name)}\b', topic)]
    if names:
        doing = _doing(lists, names[0], topic, text)
        if doing:
            return doing
    without = ' '.join(word for word in topic.split() if word not in {fold(name) for name in names} and (not names or word not in ('lien', 'quan', 'den', 'toi', 'dung', 'su', 'nhac')))
    without = ' '.join(word for word in without.split() if word != fold(product))
    counting = _COUNTS.search(text)
    without = re.sub(r'\b(?:lan|dong|muc)\b', ' ', without) if _CONCEPTS['CHANGE'].search(without) else without
    typed = [word.casefold() for word in re.findall(r'\w+', unicodedata.normalize('NFC', question))]
    best = {}
    # "Nghĩa vụ của bên A": the letter tells two lists apart.
    lettered = re.findall(r'\b(?:ben|nhom|loai|hang|phan|muc|khu|toa|lop|phu luc) [a-z]\b(?! )', without)
    for one in lists:
        for rank, title in enumerate((*one.titles, *_columns(one, without))):
            if any(name not in section_text(title) for name in lettered):
                continue
            left = _fits(without, title, typed)
            if left is not None:
                best.setdefault(one.hits[0].document_id, []).append(((left, one.kind == 'heading', rank), one))
                break
    sections = []
    for found in best.values():
        lowest = min(score for score, _ in found)
        chosen = [one for score, one in found if score == lowest]
        if len(chosen) != 1:
            continue
        one, items = chosen[0], chosen[0].items
        if names and not all(re.search(rf'\b{names[0]}\b', title, re.I) for title in one.titles[:1]):
            items = tuple(item for item in items if re.search(rf'\b{names[0]}\b', item.text))
        if items:
            sections.append(_shown(one, items, counting and not names, names[0] if len(items) < len(one.items) else '', counting or _NAMES.search(text)))
    if len(sections) != len(best):
        return None
    return sections[:4] or None


def _columns(one, topic):
    """A table may be asked for by its columns: "các loại thực phẩm và nhiệt độ bảo quản"."""
    if one.kind != 'row':
        return ()
    labels = [cell.split(':')[0].strip() for cell in one.items[0].text.split(' | ')]
    return (' '.join((*labels, *one.titles)),) if labels and re.search(rf'\b{fold(labels[0])}\b', topic) else ()


def list_followup(hits, question, earlier):
    """Each turn may lean on the one before it: "ưu điểm của A", "còn nhược điểm?", "còn B?"."""
    whole = []
    for asked in reversed(earlier[:4]):
        whole.insert(0, _continued(hits, asked, whole) or asked)
    return _continued(hits, question, whole)


def _continued(hits, question, earlier):
    """"Còn giới hạn thì sao" after "liệt kê tính năng", "còn AA?" after "SA làm được những gì": the whole question, or None."""
    left = re.sub(r'^\s*(?:thế còn|the con|vậy còn|vay con|còn|con|thế|the|vậy|vay)\s+|\s*(?:thì sao|thi sao|nữa|nua|nhỉ|ạ)?\s*[?.!]*\s*$', '', question, flags=re.I)
    if left == question.strip(' ?.!') or not left or len(left.split()) > 6:
        return None

    def answered(whole):
        try:
            return bool(list_sections(hits, whole))
        except ExecutionError:
            return False
    past = next((asked for asked in earlier[:3] if _WANTS.search(section_text(asked))), None)
    if not past:
        return None
    left = re.sub(r'^(?:của|cua)\s+', '', left)
    # What it puts in place of something alike keeps the rest: "nhược điểm" of the same system, the same of "BNI Connect".
    captions = '|'.join(sorted({re.escape(caption(label)) for hit in hits for label in _path(hit)[-1:]}, key=len, reverse=True))
    for alike in (r'(?!(?:AI|FE)\b)(?:[A-Z]{2,4}|doanh nghiệp)', captions,
                  'ưu điểm|nhược điểm|điểm mạnh|điểm yếu|uu diem|nhuoc diem|diem manh|diem yeu'):
        if alike and re.fullmatch(alike, left, re.I if alike[0] != '(' else 0):
            whole = re.sub(rf'\b(?:{alike})\b', lambda match: left, past, count=1, flags=re.I if alike[0] != '(' else 0)
            return whole if whole != past and answered(whole) else None
    return whole if answered(whole := f'liệt kê {left}') else None


def _doing(lists, name, topic, text):
    """"SA làm được những gì": what the points of the document say SA does."""
    rest = _ABLE.sub(' ', topic)
    rest = re.sub(r'\b(?:doanh nghiep|cong ty)\b' if name == 'businesses' else rf'\b{fold(name)}\b', ' ', rest)
    if not _ABLE.search(text) or not re.search(r'^[A-Z]{2,4}$|^businesses$', name) or name == 'AI' or set(rest.split()) - _ASKING - _BESIDES:
        return None
    documents = {}
    for one in lists:
        if one.kind in ('row', 'heading', 'named'):
            continue
        for item in one.items:
            if said := _clauses(item, name):
                documents.setdefault(one.hits[0].document_id, []).append((one, item, said))
    called = 'doanh nghiệp' if name == 'businesses' else name
    sections = []
    for rows in documents.values():
        if len(rows) < 2:
            continue
        lines = [_line(item, ' '.join(part[:1].upper() + part[1:].rstrip('.') + '.' for part in said)) for _, item, said in rows]
        quotes = [quote for one, item, _ in rows for quote in _quotes(one.text, item.start, item.end)]
        sections.append((rows[0][0].hits[0], f'Theo tài liệu, {called} làm các việc sau ({len(rows)} ý):\n' + '\n'.join(lines), quotes[:_MAX_QUOTES]))
    return sections or None


def _line(item, said):
    return f"- {item.code + ': ' if item.code else ''}{said}"


def _first(text):
    """The first statement of a point: what it is about."""
    return re.split(r'(?<=[a-zà-ỹ0-9)])[.;](?:\s|$)|\n', text, maxsplit=1)[0].rstrip('.;') + '.'


def _shown(one, items, counting, name, names=True):
    headed = len(one.titles) == 1 and one.above
    where = f"{'Mục ' if headed else ''}“{_tidy(one.above[-1] if headed else one.titles[0]).rstrip(':')}”"
    codes = f' ({items[0].code} đến {items[-1].code})' if items[0].code else ''
    unit = 'dòng' if one.kind == 'row' else 'mục' if one.kind in ('heading', 'named') else 'ý'
    count = f"{where} có {len(items)} {unit}{f' nhắc tới {name}' if name else codes}"
    proof = [EvidenceQuote(hit, _path(hit)[len(one.above)]) for hit in one.hits] if one.kind == 'heading' else (
        [quote for item in items for quote in _quotes(one.text, item.start, item.end)] if len(items) < 12 or name
        else _quotes(one.text, items[0].start, items[-1].end))[:_MAX_QUOTES]
    if one.kind == 'named':
        # "Nêu quyền và nghĩa vụ" wants what stands below the two names.
        below = [one.text.value[item.start:item.end].strip() for item in items]
        whole = not names and sum(map(len, below)) <= _MAX_CHARS
        return one.hits[0], f'{count}:\n' + '\n'.join(below if whole else (_line(item, item.text) for item in items)), proof
    short = [_first(item.text) for item in items]
    if counting and sum(map(len, short)) > 900:
        return one.hits[0], count + '.', proof
    foreign = one.kind not in ('row', 'heading') and not re.search(r'[à-ỹđ]', ' '.join(item.text for item in items).lower())
    room = _MAX_FOREIGN if foreign else _MAX_CHARS
    whole = [item.text for item in items]
    cut = sum(map(len, whole)) + 12 * len(whole) > room
    lines, size, notice = [], 0, ''
    for index, (item, said) in enumerate(zip(items, short if cut else whole)):
        line = _line(item, said)
        size += len(line) + 1
        if size > room + 400 or index >= _MAX_ITEMS:
            notice = f'\n(Danh sách dài, trên đây là {index} trong {len(items)} {unit}.)'
            break
        lines.append(line)
    if cut and not notice and short != whole:
        example = items[0].code
        notice = '\n(Mỗi ý ghi câu đầu.' + (f' Bạn hỏi “{example} gồm những gì” để xem đủ một ý.)' if example else ')')
    return one.hits[0], f'{count}:\n' + '\n'.join(lines) + notice, proof
