"""One detail of one person ("email của Sơn", "số điện thoại của nhóm trưởng"), read from the table of people.

A small model copies the address of a neighbouring row or misspells it, and a wrong contact looks as sure as a right one.
The server finds the row by the name and the column by its label, and copies the cell. Everything unclear is left to the reader.
"""
import re
import unicodedata

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.assistant_dialogue import has_accents
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.grounded_reader import TITLE_WORDS, person_words
from app.features.assistant.role_evidence import _KNOWN, _MEMBERS, _NAME_LABELS, _SEVERAL, _holds, _keys, _shown
from app.features.assistant.table_evidence import _table_rows, fold

# Labels of one kind of detail in Vietnamese and English documents. The first one is shown to the member.
_FIELDS = tuple(tuple(line.split(', ')) for line in (
    'email, e mail, mail, gmail, thư điện tử, hộp thư, địa chỉ email, địa chỉ mail, địa chỉ gmail, địa chỉ e mail, email address, mail address',
    'số điện thoại, điện thoại, sđt, số đt, đt, điện thoại di động, số di động, di động, số liên lạc, số phone, số máy, số điện thoại di động, '
    'đth, sđth, số đth, số dt, số điện thoại liên hệ, số điện thoại liên lạc, số liên hệ, điện thoại liên hệ, số điện thoại cá nhân, số tel, số mobile, '
    'mobile phone, phone, phone number, phone numbers, mobile, mobile number, telephone, telephone number, tel, contact number',
    'địa chỉ, nơi ở, địa chỉ liên hệ, address',
    'ngày sinh, sinh ngày, ngày tháng năm sinh, date of birth, dob, birthday, birth date',
    'năm sinh, sinh năm, year of birth',
    'giới tính, gender, sex',
    'vai trò, chức vụ, chức danh, role, position',
    'bộ phận, phòng ban, department',
    'mã số, mã, mã số sinh viên, mã sinh viên, mssv, mã sv, student id, student code, student number, roll number, id, code',
))
_EMAIL, _PHONE, _CODE = 0, 1, 8
_BORN, _YEAR, _ROLE = 3, 4, 6
_KIND = {fold(name): index for index, names in enumerate(_FIELDS) for name in names}
_BLANK = re.compile(r'\W*|\[trống\]|n/?a|none|(?:chưa|không) (?:có|rõ|cung cấp|cập nhật)', re.I)
# What a question may say besides the detail and the person. Accents are gone here, names are taken out before.
_FILLER = frozenset(
    'cua la gi bao nhieu may nao co cho toi minh em xin hoi biet voi thi the vay a nhi ha lam on giup vui long hay tim tra cuu lay dua gui '
    'trong tai lieu bao cao van ban danh sach bang nay file theo o dau thong tin nguoi ban ghi duoc so con sao va oi nhe day ay di '
    'dang hien nhu ho ten cai muon can xem doc report cu cho muc phan'.split())
_EVERYBODY = re.compile(r'(?:(?:tat ca|toan bo|ca|moi|tung|cac|nhung) )+(?:nhom|nguoi|doi)')
_CODES = re.compile(r'\b(?:ma so(?! thue\b)|ma sinh vien|mssv|ma sv|student (?:id|code|number)|roll number)\b')  # Not the "code" of a project.
# Everyday words of two syllables, one of which is also a given name.
_COMPOUNDS = frozenset(('de tai', 'tai lieu', 'tai khoan', 'tai chinh', 'anh em', 'anh chi', 'chi em', 'duy nhat', 'kha nang', 'thao luan', 'du thao', 'hoi thao', 'ban sao', 'an toan',
    'du an', 'do an', 'hoa don', 'minh hoa', 'chung minh', 'thu ky', 'thu tuc', 'ha noi', 'nam sinh', 'thanh vien', 'thanh lap', 'binh thuong', 'phuong thuc', 'huong dan', 'vinh du', 'loi ich',
    'giang vien', 'nhan vien', 'giao vien', 'quan ly', 'trang web', 'van ban', 'linh vuc', 'binh luan', 'phuc vu', 'thao tac', 'ha tang', 'nam hoc', 'viet nam', 'tieng viet', 'dung chung',
    'su dung', 'ung dung', 'nguoi dung', 'noi dung', 'hung thu', 'chi tiet', 'dia chi', 'cho minh', 'nhom minh', 'tieng anh', 'tai ve', 'tai len', 'co van', 'hoc vien', 'nhan su'))
_PLATFORM = frozenset('phan app dung ban lam code web tang ve mang team lap trinh va dev'.split())
# What only a request to reach somebody says: "muốn gọi cho Sơn thì gọi số nào".
_REACHING = frozenset('goi dien alo dung su xai bam nhan tin lien lac he ket noi bang cach phai nhac may truc tiep qua duoc kieu ra'.split())
_MEANT = (
    (re.compile(r'\b(?:thong tin |cach |cach thuc |phuong thuc |dau moi )?(?:lien (?:he|lac)|contact)\b'), (_EMAIL, _PHONE)),
    (re.compile(r'\b(?:goi(?: dien)?(?= (?:cho|toi|den|so|thoai|truc tiep)\b)|alo|nhac may|nhan tin)\b|\bso (?=(?:may|nao|cua)\b)'), (_PHONE,)),
    (re.compile(r'\b(?:thong tin|chi tiet|ho so|profile|info)\b'), None),
)
_BODY = re.compile(r' (?:(?:cua|trong) )?(?:nhom|du an|de tai|do an|doi|hiep hoi|hoi|cong ty)$')


def _tokens(text):
    return re.findall(r'[^\W_]+', unicodedata.normalize('NFC', text))


_ACCENT = {'goi': 'gọi', 'so': 'số', 'ma': 'mã', 'sinh': 'sinh', 'may': 'máy mấy may', 'dien': 'điện', 'ho': 'họ', 'ten': 'tên', 'ban': 'bạn ban bạn'}


def folded_words(said):
    """Without accents, but "gói" is not "gọi" and "sổ" is not "số" when the question is typed with them."""
    return [plain + '_' if has_accents(word) and (meant := _ACCENT.get(plain)) and unicodedata.normalize('NFC', word).casefold() not in meant.split() else plain
            for word in said for plain in (fold(word),)]


def _people(hits):
    """(name, its words, {kind or label: position}, position of the name, row) for every row that names one person."""
    for row in _table_rows(hits):
        labels = [fold(label) for label, _ in row.cells]
        names = [i for i, label in enumerate(labels) if label in _NAME_LABELS] or [
            i for i, (label, value) in enumerate(row.cells) if person_words(label, value)]
        if len(names) != 1 or len(set(labels)) != len(labels):
            continue
        name = row.cells[names[0]][1].strip()
        if not 0 < len(name) <= 80 or name == '[trống]':
            continue
        places = {}
        for i, label in enumerate(labels):
            if i != names[0]:
                places.setdefault(_KIND.get(label, label), []).append(i)
        yield name, tuple(_tokens(name)), {key: found[0] for key, found in places.items() if len(found) == 1}, names[0], row


def _asked_fields(folded, labels):
    """([kind or label], positions of the words that name them); the longest name wins: "địa chỉ email" is no address."""
    known = {**{label: label for label in labels if len(label) > 2}, **_KIND}
    fields, taken = [], set()
    for size in range(5, 0, -1):
        for start in range(len(folded) - size + 1):
            place = set(range(start, start + size))
            key = known.get(' '.join(folded[start:start + size]))
            if key == _PHONE and folded[start:start + size] in (['mobile'], ['di', 'dong']) and start and folded[start - 1] in _PLATFORM:
                continue  # "Phần mobile", "ứng dụng di động".
            if key is not None and not place & taken:
                taken |= place
                fields.append((start, key))
    return list(dict.fromkeys(key for _, key in sorted(fields))), taken


def _asked_names(said, folded, taken, people):
    """[(start, end, names)] where the question writes a name: the whole, its last words ("Sơn") or two words of it.

    Accents count when the name is typed with them: "Hương" is not "Hường", but "son" may be "Sơn".
    """
    found, given = [], {fold(own[-1]) for _, own, *_ in people if own}
    for start in range(len(said)):
        for end in range(min(len(said), start + 7), start, -1):
            if taken & set(range(start, end)):
                continue
            piece, size = said[start:end], end - start
            if size == 1 and (piece[0].islower() or not start) and any(
                    ' '.join(pair) in _COMPOUNDS and not (pair[0] in TITLE_WORDS and pair[-1] in given)
                    for pair in (folded[start:start + 2], folded[max(0, start - 1):start + 1])):
                continue  # "đề tài" is not Đức Tài.
            plain = not has_accents(' '.join(piece)) and not (size == 1 and has_accents(' '.join(said)) and not piece[0][0].isupper())
            split = fold if plain or size >= 3 else str.casefold
            asked = [split(word) for word in piece]
            exact = [name for name, own, *_ in people if _part(asked, [split(word) for word in own])]
            if split is fold and has_accents(' '.join(piece)):  # Three words with accents: the right spelling comes first.
                typed = [word.casefold() for word in piece]
                exact = [name for name, own, *_ in people if _part(typed, [word.casefold() for word in own])] or [
                    name for name, own, *_ in people if name in exact and size == len(own)]
            # "Quang Bảo" is first of all somebody whose name ends so, not "Vũ Quang Bảo Minh".
            exact = [name for name in exact if fold(name).split()[-size:] == [fold(word) for word in piece]] or exact
            if exact:
                found.append((start, end, tuple(dict.fromkeys(exact))))
                break
    kept = []
    for item in sorted(found, key=lambda item: item[0] - item[1]):
        if all(item[1] <= start or item[0] >= end for start, end, _ in kept):
            kept.append(item)
    kept.sort()
    starts = {start for start, _, _ in kept}
    # "Email của anh Sơn": "anh" is a title here although somebody is called Anh.
    kept = [item for item in kept if not (item[1] - item[0] == 1 and folded[item[0]] in TITLE_WORDS and item[1] in starts)]
    after = [index for index, (start, _, _) in enumerate(kept) if 'cua' in folded[max(0, start - 2):start]
             and (folded[start - 1] == 'cua' or folded[start - 1] in TITLE_WORDS)]
    if after:
        # "Cho minh xin email cua son": the name follows "của", with those joined to it by "và".
        chosen = [kept[after[0]]]
        for item in kept[after[0] + 1:]:
            if set(folded[chosen[-1][1]:item[0]]) <= TITLE_WORDS | {'va', 'voi'}:
                chosen.append(item)
        kept = chosen
    return kept


def _part(asked, own):
    size = len(asked)
    return own[-size:] == asked or size >= 2 and any(own[i:i + size] == asked for i in range(len(own) - size + 1))


def meant_fields(text, people):
    """(details, text without the words) of a question that names none: "liên hệ với Sơn", "gọi Sơn số nào", "thông tin của Sơn"."""
    listed = list(dict.fromkeys(key for _, _, places, _, row in people for key, _ in sorted(places.items(), key=lambda item: item[1])))
    for pattern, fields in _MEANT:
        if pattern.search(text):
            found = [key for key in listed if fields is None and (isinstance(key, int) or len(key) > 3) or fields and key in fields]
            return found, pattern.sub(' ', text) if found else text
    return [], text


def _shape(key, value):
    """An address or a number that looks like one; other cells only have to be filled in."""
    if _BLANK.fullmatch(value) or len(value) > 200:
        return False
    return '@' in value if key == _EMAIL else len(re.findall(r'\d', value)) >= 6 if key == _PHONE else True


def _named(key, label):
    return _FIELDS[key][0] if isinstance(key, int) else label


def _called(key, people):
    """A column the service has no word for is called what its own header says: "độ tuổi", not "do tuoi"."""
    label = next((row.cells[places[key]][0].strip() for _, _, places, _, row in people if key in places), key) if isinstance(key, str) else ''
    return _named(key, label if label[:2].isupper() else label[:1].lower() + label[1:])


def _parsed(question, people):
    """(fields, names or None, role or '') when the question asks for nothing but details of somebody."""
    said = _tokens(question)
    folded = folded_words(said)
    if len(said) > 30 or '@' in question or any(re.search(r'\d{3}', word) for word in said):
        return None
    fields, taken = _asked_fields(folded, {key for _, _, places, _, _ in people for key in places if isinstance(key, str)})
    meant = not fields
    if meant:
        fields, left = meant_fields(' '.join(folded), people)
        gone = list(left.split())
        taken = {i for i, word in enumerate(folded) if word not in gone}
    if not fields:
        return None
    if folded[-1] in ('khong', 'ko', 'chua', 'k') and 'co' in folded:
        said, folded = said[:-1], folded[:-1]  # "Trưởng nhóm có số điện thoại không": the number is the answer.
    names = _asked_names(said, folded, taken, people)
    used = taken | {i for start, end, _ in names for i in range(start, end)}
    rest = [word for i, word in enumerate(folded) if i not in used and not (word in TITLE_WORDS and any(i + 1 == start for start, _, _ in names))]
    text = ' '.join(rest)
    if names and set(rest) <= _FILLER | _REACHING:
        return fields, names, ''
    if set(rest) <= _FILLER:
        if names:
            return fields, names, ''
        return None if not (stranger := _stranger(said, folded, taken)) else (fields, None, stranger)
    who = re.search(r'\bcua (.+)$', text)
    who = re.sub(r'(?: (?:la|gi|bao nhieu|the nao|nao|vay|a|nhi|the|thi|sao|trong|tai lieu|bao cao|danh sach|nay))+$', '', who[1] if who else text)
    if _EVERYBODY.fullmatch(who) and not names:
        return fields, (), 'everybody'
    for role in (who, _SEVERAL.sub('', who), _BODY.sub('', _SEVERAL.sub('', who))):
        for form in (role, f'nguoi {role}'):
            if form in _KNOWN and (names or set(text.split()) - set(who.split()) <= _FILLER):
                return fields, names, form
    # "Muốn gọi cho nhóm trưởng thì gọi số nào": the role stands somewhere among words that only ask.
    for size in range(5, 1, -1):
        for start in range(len(rest) - size + 1):
            role = ' '.join(rest[start:start + size])
            if role in _KNOWN and not names and set(rest[:start] + rest[start + size:]) <= _FILLER | _REACHING | {'nhom', 'du', 'an', 'de', 'tai', 'doi', 'thi', 'ban', 'cac', 'nhung'}:
                return fields, (), role
    return (fields, None, stranger) if not names and (stranger := _stranger(said, folded, taken)) else None


def _stranger(said, folded, taken):
    """A name after "của" that the list does not have ("email của Nguyễn Văn Bình"), '' for anything else."""
    place = next((i for i in range(len(folded) - 1, -1, -1) if folded[i] == 'cua' and i not in taken), None)
    run = []
    for i in range(place + 1 if place is not None else len(said), len(said)):
        if said[i][0].isupper() and i not in taken:
            run.append(folded[i])
        elif run:
            return ' '.join(run) if folded[i] in _FILLER else ''  # "Hiệp hội …" is no personal name.
        elif folded[i] not in TITLE_WORDS:
            return ''
    return ' '.join(run)


def detail_sections(hits, question):
    """Sections per document with the details asked for. None leaves the question to the reader."""
    people = list(_people(hits))
    parsed = _parsed(question, people) if len(people) > 1 else None
    if not parsed:
        return None
    fields, names, role = parsed
    text = ''.join(f' {fold(hit.content)} ' for hit in hits)
    known = {key for _, _, places, _, _ in people for key in places}
    if names is None:
        # Nobody of this name: the model would hand out the address of somebody else.
        if set(fields) & {_EMAIL, _PHONE, _CODE} and set(fields) <= known | {_CODE} and f' {role} ' not in text:
            raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
        return None
    if role == 'everybody':
        chosen = people
    else:
        wanted = {name for _, _, found in names for name in found}
        titles = [row.cells[places[_ROLE]][1] if _ROLE in places else '' for _, _, places, _, row in people]
        # The leader is one of the members, the supervisor is not.
        holding = {item[0] for item, title in zip(people, titles) if role and title and (
            _holds((role,), title) or _KNOWN[role] == _KNOWN['thanh vien'] and _keys(title) & _MEMBERS)}
        chosen = [item for item in people if (not wanted or item[0] in wanted) and (not role or item[0] in holding)]
    if not chosen or len({item[0] for item in chosen}) > 15:
        return None
    documents, answered = {}, set()
    for name, _, places, start, row in chosen:
        for key in fields:
            place = places.get(key)
            value = row.cells[place][1].strip() if place is not None else ''
            if place is None or not _shape(key, value):
                continue
            answered.add((name, key))
            shown = _shown(value) if key == _ROLE else value
            first, last = sorted((start, place))
            rows = documents.setdefault(row.hit.document_id, {})
            rows.setdefault((name, key, shown), (_named(key, row.cells[place][0]), EvidenceQuote(row.hit, ' | '.join(row.parts[first:last + 1]))))
    if not answered:
        return _unlisted(fields, chosen, people, text)
    sections = []
    for rows in documents.values():
        lines = [(f'{label[:1].upper()}{label[1:]} của {name} là {value}' if len(rows) == 1 else f'{name} – {label}: {value}')
                 for (name, _, value), (label, _) in rows.items()]
        missing = [f'{name} – {_called(key, people)}: tài liệu không ghi' for name in dict.fromkeys(item[0] for item in chosen)
                   for key in fields if (name, key) not in answered] if len(chosen) > 1 or len(fields) > 1 else []
        quotes = list({(quote.hit.chunk_id, quote.quote): quote for _, quote in rows.values()}.values())
        sections.append((quotes[0].hit, '\n'.join((*lines, *missing)), quotes))
    return sections


def blank_cells(fields, chosen):
    """The list has the column but nothing in it for these people: say so, with another way to reach them."""
    names = list(dict.fromkeys(item[0] for item in chosen))
    lines = [f"Tài liệu không ghi {' và '.join(_called(key, chosen) for key in fields)} của {', '.join(names)}."]
    other = next((key for key in (_EMAIL, _PHONE) if key not in fields and set(fields) & {_EMAIL, _PHONE}), None)
    quotes = []
    for name, _, places, start, row in chosen:
        value = row.cells[places[other]][1].strip() if other in places else ''
        spots = [start, *(places[key] for key in fields if key in places)]
        if value and _shape(other, value):
            lines.append(f'{_named(other, other)[:1].upper()}{_named(other, other)[1:]} của {name}: {value}')
            spots.append(places[other])
        quotes.append(EvidenceQuote(row.hit, ' | '.join(row.parts[min(spots):max(spots) + 1])))
    return chosen[0][4].hit, '\n'.join(lines), quotes[:16]


def _unlisted(fields, chosen, people, text):
    """The people are in the list, the detail is not: say so instead of letting the model pick a figure that is near."""
    if all(any(key in item[2] for key in fields) for item in chosen) and all(isinstance(key, int) for key in fields):
        return [blank_cells([key for key in fields if any(key in item[2] for item in chosen)], list({item[0]: item for item in chosen}.values()))]
    if len(fields) != 1 or not isinstance(fields[0], int):
        return None
    key, rows = fields[0], {item[0]: item for item in chosen}
    column = any(key in places for _, _, places, _, _ in chosen)
    mentioned = any(text.count(f' {fold(name)} ') > sum(item[0] == name for item in people) for name in rows)
    spoken = _CODES.search(text) if key == _CODE else any(f' {fold(name)} ' in text for name in _FIELDS[key] if len(name) > 3)
    if not column and mentioned and spoken or key == _YEAR and any(_BORN in places for _, _, places, _, _ in chosen):
        return None  # The document may say it somewhere else.
    if key == _CODE and len(rows) == 1:
        (name, _, places, start, row), = rows.values()
        place = places.get(_EMAIL)
        address = row.cells[place][1].strip() if place is not None else ''
        if re.search(r'\d{4,}[^@]*@', address):
            first, last = sorted((start, place))
            return [(row.hit, f'Tài liệu không có mục mã số riêng cho {name}. Email của người này có chứa một dãy số, có thể là mã số: {address}',
                     [EvidenceQuote(row.hit, ' | '.join(row.parts[first:last + 1]))])]
    raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)

