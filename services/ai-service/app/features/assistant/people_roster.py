"""Everybody of a list of people: "tất cả thành viên", "nhóm có mấy người", "số điện thoại của các bạn trong nhóm".

A small model forgets the leader, miscounts, or hands out one number for the whole group. The question is taken apart instead of
compared with set phrases: whom it is about, which details it wants, and whether it asks who lacks one. A word that none of these
explains ("thành viên nào phụ trách kiểm thử") leaves the question to the reader.
"""
import re

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.document_sections import SectionClarification, section_text
from app.features.assistant.grounded_reader import person_words
from app.features.assistant.numbered_sections import caption, document_reference, scoped_hits
from app.features.assistant.person_details import (
    _EMAIL, _FILLER, _PHONE, _REACHING, _ROLE, _asked_fields, _asked_names, _called, _people, _shape, _tokens, blank_cells, folded_words, meant_fields)
from app.features.assistant.role_evidence import _KNOWN, _MEMBERS, _asked_role, _holds, _keys, _shown
from app.features.assistant.role_evidence import _people as _posts
from app.features.assistant.table_evidence import fold

_MOST = 40
_MAX_CHARS = 3400
_MAX_QUOTES = 28  # The back end accepts 32 for one answer.

_TEAM = r'(?:nhom|du an|de tai|do an|khoa luan|luan van|doi|team|project)'
_GUIDE = re.compile(r'\b(?:(?:thay co(?: giao)?|thay|co|giang vien|giao vien|nguoi|gv|can bo)(?: (?:phu trach )?huong dan)|gvhd|giang vien|giao vien|thay co(?: giao)?|thay giao|co giao|mentors?|supervisors?)\b')
_MEMBER = re.compile(r'\b(?:thanh vien|(?:team |group )?members?|sinh vien|hoc sinh|hoc vien)\b')
_PEOPLE = re.compile(r'\b(?:moi nguoi|tat ca nguoi|con nguoi|nguoi|nhan su|nhan luc|nhan vien|can bo|(?:cac|nhung|may) (?:ban|anh chi(?: em)?|anh em|ban sinh vien)|anh em|doi ngu|tac gia|ca (?:nhom|doi|team))\b')
_WHO = re.compile(r'\b(?:nhung |co )?ai\b')
_EXACT = re.compile(r'\b(?:(?:vai tro|chuc vu|chuc danh|role|position)(?: (?:la|chi la))?|chi(?: (?:la|lam))?) (?=(?:thanh vien|member)\b)')
_BESIDES = re.compile(r'\b(?:ngoai(?: tru)?|tru|khong (?:tinh|ke|bao gom|gom)|chua (?:tinh|ke))(?: (?:ra|ca|den))? (?P<role>[a-z ]+)$')
_FAMILY = re.compile(r'\b(?:mang |co |la )?ho (?!(?:va|ten|la|co|gi|cua|nao)\b)([a-z]+)(?: (?:trong|cua|o) .*| khong)?$')
_ORDINALS = {word: number for number, words in enumerate(('nhat 1 mot', 'hai nhi 2', 'ba 3', 'tu bon 4', 'nam 5', 'sau 6', 'bay 7', 'tam 8', 'chin 9', 'muoi 10'), 1) for word in words.split()}
_PLACE = re.compile(r'\b(?:(?:dung |o vi tri |xep )?thu (?P<number>\w+)|(?P<first>dau tien)|(?P<last>cuoi cung|cuoi))(?: (?:trong|cua) (?:danh sach|bang|nhom))?\b')
_THAT = r'(?:ta|ay|do|nay|kia|noi tren|vua (?:roi|neu|noi|ke)|tren)'
_ONE = re.compile(rf'\b(?:nguoi|ban|anh|chi|thay|co|em|ong|ba|vi|thanh vien|sinh vien|giang vien) {_THAT}\b')
_SEVERAL = re.compile(rf'\b(?:nhung|cac|may|hai|ba|bon|\d) (?:nguoi|ban|anh|chi|thay|co|em|vi|thanh vien|sinh vien|giang vien)(?: \w+)? {_THAT}\b'
                      r'|\b(?:cua|cho|voi|ve|goi|la|lien he|con|the) ho\b(?! (?:ten|va))|^ho\b(?! (?:ten|va))|\bca (?:hai|ba|bon)\b(?: nguoi)?')
_LACK = re.compile(r'\b(?:khong|chua|ko|thieu|chang)(?: (?:co|ghi|duoc ghi|cung cap|de|dien|khai|cap nhat|thay))* ?$')
_ORGANISATION = re.compile(r'\b(?:hiep hoi|cong ty|doanh nghiep|to chuc|cau lac bo|clb)\b')
_LISTING = _FILLER | frozenset(
    'ke tat ca moi tung cac nhung het gom co may nhieu ten ho va neu ra dem do nhom doi team project trong lam thuoc ve nhau vay dang duoc luon '
    'nguoi mot hai ba bon nam sau bay tam chin muoi khong ko phai roi nua cung list full all the of rieng kem theo lai giup'.split())
# Words that only mean this together: "gia" of "tham gia" is not a price, "dựng" of "xây dựng" not the head of a group.
_TOGETHER = re.compile(r'\b(?:liet ke|danh sach|day du|toan bo|co mat|tong (?:cong|so)|so luong|hien (?:nay|tai|dang)|du an|de tai|do an|khoa luan|luan van|tham gia|thuc hien'
                       r'|phat trien|xay dung|tao (?:nen|ra)|lam (?:nen|ra)|bao gom|chi tiet|cu the|vai tro|chuc vu|bang cach|bao cao|van ban|tai lieu)\b')


def _table(hits):
    """People only: a table of products has a column "Tên" too."""
    return [item for item in _people(hits) if _ROLE in item[2] or person_words(*item[4].cells[item[3]])]


def _title(item):
    _, _, places, _, row = item
    return row.cells[places[_ROLE]][1].strip() if _ROLE in places else ''


def _is_guide(title):
    guides = {_KNOWN[name] for name in ('nguoi huong dan', 'co van', 'giang vien phan bien')}
    return bool(title) and _keys(title) <= guides


def _elsewhere(people, hits, key):
    """The document has an address or a number of its own besides those in the list."""
    listed = {row.cells[places[key]][1].strip() for _, _, places, _, row in people if key in places}
    pattern = r'[\w.+-]+@[\w-]+\.[\w.-]+' if key == _EMAIL else r'(?<![\w-])(?:\+84|0)\d(?:[ .-]?\d){7,9}(?!\w)'
    return any(found.strip('.') not in listed and not any(found.strip('.') in value for value in listed)
               for hit in hits for found in re.findall(pattern, hit.content))


def _parsed(question, hits, people, alone):
    """(group, fields, whether only those without or with them, exact, role left out, place in the list) or None when a word of the question stays unexplained."""
    if re.search(r'\bAI\b', question) and not question.isupper():
        return None
    # "Nhóm GFA26SE027": a code of the document only says which group.
    written = {word for hit in hits for word in _tokens(hit.content)}
    said = [word for word in _tokens(question) if not (re.fullmatch(r'(?=\w*[A-Za-z])\w*\d\w*', word) and word.upper() in written)]
    folded = folded_words(said)
    if len(said) > 30 or '@' in question or any(re.search(r'\d{3}', word) for word in said):
        return None
    plain = ' '.join(folded)
    if re.search(r'\bnguoi (?:dung|ban|mua|su dung|lao dong|dai dien|quan tri)\b|\bnghia la\b', plain) or (
            re.search(r'\bgi\b|\bla (?:nhu )?the nao$', plain) and not re.search(r'\b(?:ten|lien he|lien lac|goi|thong tin)\b', plain) and not _asked_fields(folded, set())[0]):
        return None  # What a member is, not who the members are.
    labels = {key for _, _, places, _, _ in people for key in places if isinstance(key, str)} - {'nhom', 'du an', 'de tai', 'nguoi', 'danh sach', 'ghi chu'}
    fields, taken = _asked_fields(folded, labels)
    if _asked_names(said, folded, taken, people):
        return None  # About one person.
    text = ' '.join(re.sub(r'\b(?:trong|theo|o|cua) (?:report|tai lieu|bao cao|van ban|file)\b', ' ', ' '.join(folded)).split())
    besides = _BESIDES.search(text)
    out = None
    if besides:
        out = next((role for size in range(5, 0, -1) if (role := ' '.join(besides['role'].split()[:size])) in _KNOWN), None)
        if out is None:
            return None
        text = text.replace(besides[0], ' nguoi ' + besides['role'].removeprefix(out), 1)
    place = _PLACE.search(text)
    if place:
        nth = 1 if place['first'] else -1 if place['last'] else _ORDINALS.get(place['number'])
        if nth is None:
            return None
        text = text.replace(place[0], ' ', 1)
    else:
        nth = None
    exact, text = bool(_EXACT.search(text)), _EXACT.sub(' ', text)
    if exact:
        fields = [key for key in fields if key != _ROLE]
    # Words of the details, longest first, each replaced by a mark that says where it stood.
    for name in sorted({' '.join(folded[i:j]) for i in range(len(folded)) for j in range(i + 1, min(len(folded), i + 5) + 1)
                        if set(range(i, j)) <= taken and _asked_fields(folded[i:j], labels)[0]}, key=len, reverse=True):
        text = re.sub(rf'\b{re.escape(name)}\b', '#', text)
    lacking = bool(fields and any(_LACK.search(text[:match.start()]) for match in re.finditer('#', text)))
    having = bool(re.search(r'\b(?:ai|nao) (?:da )?co #', text))
    if not fields:
        fields, text = meant_fields(text, people)
        about_all = bool(re.search(r'\b(?:thong tin|chi tiet|ho so|profile)\b', plain)) and not re.search(r'\b(?:lien (?:he|lac)|contact)\b', plain)
    else:
        about_all = False
    group = None
    if _GUIDE.search(text):
        group, text = 'guides', _GUIDE.sub(' ', text)
    if _MEMBER.search(text):
        text = re.sub(r'\b(?:truong nhom|nhom truong|(?:team )?leader)\b', ' ', text)  # One of them anyway.
        group, text = 'everybody' if group else 'members', _MEMBER.sub(' ', text)
    rest = set(re.findall(r'[a-z0-9_]+', _TOGETHER.sub(' ', text)))
    asks = bool(_WHO.search(text))
    if group is None and _PEOPLE.search(text):
        group = 'everybody'
    elif group is None and asks and (
            re.search(rf'\b{_TEAM}\b', text) or lacking or besides or 'danh sach' in text or fields and not any(_elsewhere(people, hits, key) for key in fields if key in (_EMAIL, _PHONE))):
        group = 'everybody'
    elif group is None and re.search(r'\b(?:nhom|doi|team)\b', text) and (about_all or not fields and re.search(r'\bdanh sach\b', text)):
        group = 'everybody'
    elif group is None and fields and not about_all and set(fields) != {_ROLE}:
        # "Số điện thoại" alone, "sđt của nhóm": of everybody, unless the document has one for all of them.
        team = bool(re.search(rf'\b{_TEAM}\b', text))
        if (team or alone) and not any(_elsewhere(people, hits, key) for key in fields if key in (_EMAIL, _PHONE)) and set(fields) <= {_EMAIL, _PHONE}:
            group = 'everybody'
    if group is None:
        return None
    if _PEOPLE.search(text):
        rest = set(re.findall(r'[a-z0-9_]+', _TOGETHER.sub(' ', _PEOPLE.sub(' ', text))))
    names = {word for word, spoken in zip(folded, said) if spoken[0].isupper() or spoken.islower()} & _products(hits, people)
    unknown = rest - _LISTING - {'ai', 'khac', 'con', 'ra', 'lai'} - ({'chua', 'thieu', 'chang', 'dien', 'khai', 'cap', 'nhat'} if lacking else set()) - (_REACHING if fields else set()) - names
    if unknown:
        return None
    if group == 'members' and not any(_keys(_title(item)) & _MEMBERS for item in people) and (
            _ORGANISATION.search(text) or not re.search(rf'\b{_TEAM}\b', text)):
        return None  # The members of an association are companies, not the people of its board.
    return group, fields, 'without' if lacking else 'with' if having else '', exact, out, nth


def _products(hits, people):
    """Names of the project ("BizConnect"): capitals inside a word, and nobody's name."""
    persons = {fold(word) for _, own, *_ in people for word in own}
    return {fold(word) for hit in hits for word in re.findall(r'\b[A-Z][a-z]+[A-Z]\w*\b', hit.content)} - persons


def roster_sections(hits, question, alone=True):
    """Sections per document that list the people asked about. None leaves the question to the readers below."""
    chosen, _ = scoped_hits(question, hits, document_reference(section_text(question)))
    people = _table(chosen or hits)
    if len({item[0] for item in people}) < 2:
        return None
    names, _ = _asked_role(question, ''.join(f' {fold(hit.content)} ' for hit in hits), list(_posts(hits)))
    if any(_KNOWN.get(name, _KNOWN['thanh vien']) not in (_KNOWN['thanh vien'], _KNOWN['nguoi huong dan']) for name in names):
        return None  # "Ai đứng đầu nhóm" asks who holds a post.
    family, whom = _FAMILY.search(fold(question)), ''
    if family:
        spoken = next(word for word in reversed(_tokens(question)) if fold(word) == family[1])
        same = [item for item in people if (fold(item[1][0]) if fold(spoken) == spoken.casefold() else item[1][0].casefold()) == spoken.casefold()]
        if not same and any(fold(item[1][0]) == family[1] for item in people) or not same and not spoken[0].isupper():
            return None
        if not same:
            raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
        whom = f' họ {same[0][1][0]}'
        people, question = same, re.sub(rf'(?i)\bh[ọo]\s+(?:là\s+)?{re.escape(spoken)}\b', ' trong nhóm ', question)
    parsed = _parsed(question, hits, people, alone)
    if not parsed:
        return None
    group, fields, only, exact, out, nth = parsed
    pointed = ' '.join(folded_words(_tokens(question)))
    if _ONE.search(pointed) and not _SEVERAL.search(pointed):
        raise SectionClarification('Bạn muốn hỏi về ai? Vui lòng ghi rõ tên, ví dụ “số điện thoại của ' + people[-1][1][-1] + '”.')
    documents = {}
    for item in people:
        documents.setdefault(item[4].hit.document_id, {}).setdefault((item[0], _title(item)), item)
    sections = []
    for rows in list(documents.values())[:4]:
        section = _listed(list(rows.values()), group, fields, only, exact, out, nth, whom, _MAX_QUOTES // min(4, len(documents)))
        if section:
            sections.append(section)
    if not sections and group == 'guides':
        return None
    return sections or None


def _listed(people, group, fields, only, exact, out, nth, whom, most):
    core, guides = [item for item in people if not _is_guide(_title(item))], [item for item in people if _is_guide(_title(item))]
    if exact:
        core, guides = [item for item in core if _holds(('thanh vien',), _title(item))], []
    if out:
        core, guides = ([item for item in part if not _holds((out,), _title(item))] for part in (core, guides))
    # The leader is one of the members. The supervisor is not, but is named: leaving somebody out reads as if the list ended there.
    shown = guides if group == 'guides' else core + guides
    if nth:
        # "Người thứ 3 trong danh sách": in the order of the document.
        shown = [item for item in people if any(item is one for one in (core if group == 'members' else shown))]
        if not 0 < abs(nth) <= len(shown):
            raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
        shown = core = [shown[nth if nth < 0 else nth - 1]]
        guides = []
    details = [key for key in fields if key != _ROLE and any(key in item[2] for item in shown)]
    if only == 'with' and details:
        core, guides = ([item for item in part if any(_filled(item, key) for key in details)] for part in (core, guides))
        shown = guides if group == 'guides' else core + guides
        if not shown:
            return None
    if not shown or len(shown) > _MOST and not details or fields and not details and set(fields) != {_ROLE}:
        return None
    if details and only != 'without' and all(not _filled(item, key) for item in shown for key in details):
        return blank_cells(details, shown)
    if only == 'without':
        if not details:
            return None
        without = [item for item in shown if any(not _filled(item, key) for key in details)]
        what = ' hoặc '.join(_called(key, shown) for key in details)
        if not without:
            return shown[0][4].hit, f'Tất cả {len(shown)} người trong danh sách đều có {what}.', _proof(shown, details, most)
        return (without[0][4].hit, f'Có {len(without)} người tài liệu không ghi {what}:\n' + '\n'.join(_line(item, ()) for item in without),
                _proof(without, details, most))
    if nth:
        return shown[0][4].hit, _line(shown[0], details)[2:], _proof(shown, details, most)
    lines, headings = [], list(dict.fromkeys(item[4].heading for item in shown))
    for heading in headings:
        part = [item for item in shown if item[4].heading == heading]
        if len(headings) > 1:
            lines.append(caption(heading.strip('[]').split(' › ')[-1]) + ':')
        lines += [_line(item, details) for item in part]
    return shown[0][4].hit, _opening(core, guides, group, details, exact, out, whom) + '\n' + _cut(lines), _proof(shown, details, most)


def _cut(lines):
    size = kept = 0
    for line in lines:
        size += len(line) + 1
        if size > _MAX_CHARS:
            return '\n'.join(lines[:kept]) + f'\n(Danh sách dài, trên đây là {kept} dòng đầu trong {len(lines)} dòng.)'
        kept += 1
    return '\n'.join(lines)


def _opening(core, guides, group, details, exact, out, whom):
    what = ' và '.join(_called(key, [*core, *guides]) for key in details)
    what = f'{what[:1].upper()}{what[1:]} của ' if what else ''
    if group == 'guides':
        return f'{what}{len(guides)} người hướng dẫn:' if what else f'Có {len(guides)} người hướng dẫn:'
    team = any(_keys(_title(item)) & _MEMBERS for item in core)
    if not team or exact or out or whom:
        many = f"{len(core) + len(guides)} {'thành viên' if exact else 'người'}{whom}"
        return f'{what}{many}:' if what else f'Danh sách có {many}:'
    leads = any(_holds(('truong nhom',), _title(item)) for item in core)
    many = f"{len(core)} thành viên{' (tính cả trưởng nhóm)' if leads else ''}" + (f' và {len(guides)} người hướng dẫn' if guides else '')
    return f'{what}{many}:' if what else f'Nhóm có {many}:'


def _filled(item, key):
    place = item[2].get(key)
    return place is not None and _shape(key, item[4].cells[place][1].strip())


def _line(item, details):
    name, title = item[0], _title(item)
    title = '' if title == '[trống]' else _shown(title) if title else ''
    if not details:
        return f'- {name} – {title}' if title else f'- {name}'
    values = [item[4].cells[item[2][key]][1].strip() if _filled(item, key) else 'tài liệu không ghi' for key in details]
    said = values[0] if len(details) == 1 else '; '.join(f'{_called(key, [item])} {value}' for key, value in zip(details, values))
    return f"- {name}{f' ({title})' if title else ''}: {said}"


def _proof(shown, details, most):
    """One contiguous piece of each row, without the contact details nobody asked for."""
    quotes = {}
    for _, _, places, start, row in shown:
        spots = [start, *(places[key] for key in (*details, *((_ROLE,) if not details else ())) if key in places)]
        first, last = min(spots), max(spots)
        if not details and last - first > 1:
            first = last = start
        quote = ' | '.join(row.parts[first:last + 1])
        quotes.setdefault((row.hit.chunk_id, quote), EvidenceQuote(row.hit, quote))
    return list(quotes.values())[:most]


def _signed(own, hits, asked):
    """"BinhNV" stands in the line the question is about ("lần sửa ngày 25/11/2026 do ai thực hiện")."""
    short = re.compile(rf"\b{fold(own[-1])}{''.join(fold(word)[0] for word in own[:-1])}\d*\b")
    wanted = {word for word in asked.split() if (len(word) > 2 or word.isdigit()) and word not in _LISTING and word not in _FILLER}
    return any(short.search(plain) and wanted & set(plain.split()) for hit in hits for line in hit.content.splitlines()[1:]
               for plain in (fold(line),) if ' | ' not in line or not re.search(r'@', line))


def groundless_person(hits, question, answer):
    """The model names a plain member for "thành viên nào phụ trách AI", though the list says nothing about anybody's task."""
    if not re.search(r'\b(?:[Aa]i|(?:người|thành viên|bạn|sinh viên) nào)\b', question, re.I if question.islower() else 0) and not re.search(
            r'\b(?:nguoi|thanh vien|ban|sinh vien) nao\b', fold(question)):
        return False
    if re.search(r'\b(?:lanh dao|dung dau|quan ly|truong|dieu hanh|dan dat|dai dien|trach nhiem|lead\w*)\b', fold(question)):
        return False
    people = _table(hits)
    said, text = f' {fold(answer)} ', ''.join(f' {fold(hit.content)} ' for hit in hits)
    named = [item for item in people if f' {fold(item[0])} ' in said]
    asked = f' {fold(question)} '
    return bool(named) and all(
        _keys(_title(item)) <= _MEMBERS and all(isinstance(key, int) for key in item[2])
        and text.count(f' {fold(item[0])} ') <= sum(other[0] == item[0] for other in people)
        and not _signed(item[1], hits, asked)
        and f' {fold(item[1][-1])} ' not in asked for item in named)


# ---- whose number is this ----
def owner_sections(hits, question):
    """"Số 0912… là của ai": the row that has the number or the address."""
    text = section_text(question)
    address = re.search(r'[\w.+-]+@[\w.-]+\w', question)
    number = re.search(r'(?<![\w])(?:\+84|84|0)\d(?:[ .-]?\d){7,9}(?!\w)', question)
    if not (address or number) or not re.search(r'\b(?:ai|nguoi nao|ban nao|thanh vien nao|chu nhan)\b', text):
        return None
    people = list(_people(hits))
    key = _EMAIL if address else _PHONE
    asked = _digits(number[0]) if number else address[0].casefold()
    found = {item[0]: item for item in people if key in item[2]
             and (asked in _values(item[4].cells[item[2][key]][1], key))}
    if not found:
        if len(people) > 1 and not any(asked in _values(hit.content, key) for hit in hits):
            raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
        return None
    what = 'Email' if address else 'Số điện thoại'
    items = list(found.values())[:4]
    said = [f"{item[0]}{f' – {_shown(_title(item))}' if _title(item) not in ('', '[trống]') else ''}" for item in items]
    return [(items[0][4].hit, f"{what} này là của {'; '.join(said)}.", _proof(items, [key], 4))]


def _digits(value):
    return re.sub(r'^84', '0', re.sub(r'\D', '', value))


def _values(text, key):
    if key == _EMAIL:
        return {found.casefold() for found in re.findall(r'[\w.+-]+@[\w.-]+\w', text)}
    return {_digits(found) for found in re.findall(r'(?<![\w])(?:\+84|84|0)\d(?:[ .-]?\d){7,9}(?!\w)', text)}
