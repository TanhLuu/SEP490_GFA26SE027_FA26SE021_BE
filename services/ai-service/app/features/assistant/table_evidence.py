"""Bind explicit table questions to their original sections, rows and columns."""
from dataclasses import dataclass
import re

from app.documents.docx_tables import Row, Span, header_candidate
from app.features.assistant.assistant_grounding import words
from app.features.assistant.document_sections import leading_section
from app.features.assistant.document_evidence import EvidenceQuote


def fold(text):
    return ' '.join(words(text))


_HEADERS = {
    'full name': 'họ tên', 'name': 'tên', 'role': 'vai trò', 'position': 'chức vụ',
    'product name': 'tên sản phẩm', 'product': 'sản phẩm', 'sku': 'mã hàng',
    'quantity': 'số lượng', 'price': 'đơn giá', 'department': 'bộ phận',
    'unit': 'đơn vị', 'status': 'trạng thái', 'company name': 'tên công ty',
}
_ROLES = {
    'leader': 'trưởng nhóm', 'team leader': 'trưởng nhóm', 'member': 'thành viên',
    'team member': 'thành viên', 'supervisor': 'giảng viên hướng dẫn',
    'advisor': 'cố vấn',
}


_ROSTER = re.compile(
    r'(?:(?:hay|vui long) )?(?:(?:liet ke|danh sach|cho (?:toi|minh) biet) )?'
    r'(?:(?:ho va ten|ho ten|ten)(?: va vai tro)? (?:cua )?)?'
    r'(?:(?:tat ca )?(?:cac|nhung) )?thanh vien'
    r'(?: (?:cua |trong )?(?:nhom(?: du an)?|du an|doi))?'
    r'(?: (?:trong|cua|theo) (?:tai lieu|bao cao|van ban|bang)(?: nay)?)?'
    r'(?: (?:la|gom|bao gom|co) (?:nhung )?ai)?')


_ROLE_REQUEST = re.compile(
    r'(?:(?:nhung )?ai la |(?:liet ke |danh sach )?(?:cac )?)'
    r'(truong nhom|giang vien huong dan|co van)'
    r'(?: (?:(?:trong|cua) )?(?:tai lieu|bao cao|du an|nhom)(?: nay)?)?'
    r'(?: la (?:nhung )?ai)?')


def roster_request(question):
    """Return the requested scope, leaving other filters to semantic reading."""
    query = fold(question)
    # A roster already includes each member's role. Keep unrelated filters intact.
    if re.fullmatch(
        r'(?:nhom(?: du an)?|du an|doi) (?:gom|bao gom|co) (?:nhung |cac )?(?:thanh vien nao|ai)'
        r'(?: (?:va )?(?:ai la truong nhom|truong nhom la ai))?', query
    ):
        return 'team'
    if query != 'thanh vien' and _ROSTER.fullmatch(query):
        return 'team'
    role = _ROLE_REQUEST.fullmatch(query)
    return role[1] if role else None


def list_request(question):
    return bool(roster_request(question) or re.search(r'\b(liet ke|danh sach|gom nhung ai|nhung ai la)\b', fold(question)))


def _columns(keys, query):
    # Only project fields explicitly requested. Extra qualifiers require semantic reading.
    remaining = re.sub(r'\b(hay|vui long|liet ke|danh sach|tat ca|day du|trong bang|trong tai lieu|va)\b', ' ', query)
    remaining = ' '.join(remaining.split())
    chosen = []
    for i in sorted(range(len(keys)), key=lambda j: -len(keys[j])):
        key = fold(keys[i])
        if key in {'email', 'so dien thoai', 'dia chi', 'mat khau'} or key.startswith('cot '):
            continue
        remaining, count = re.subn(r'\b' + re.escape(key) + r'\b', ' ', remaining)
        if count:
            chosen.append(i)
    return sorted(chosen) if not remaining.strip() and len(chosen) >= 2 else []


_NAME_HEADERS = {'ho ten', 'ho va ten', 'full name', 'name', 'ten'}
_ROLE_HEADERS = {'role', 'vai tro', 'chuc vu', 'position'}


def _projection(labels, query, scope):
    if any(not key or len(key) > 70 for key in labels) or len(set(labels)) != len(labels):
        return [], False
    # A filtered request ("nhóm A", "ở Hà Nội", etc.) cannot be answered
    # by projecting every row. Only accept unqualified roster vocabulary.
    roster = re.sub(
        r'\b(thanh vien|nhom|leader|member|truong|ho ten|vai tro|ai|la|gom|nhung|trong|tai lieu|'
        r'du an|thuc hien|hay|liet ke|day du|tung|va|khong tinh|giang vien huong dan|'
        r'theo|bang|thong tin|cua|nguoi|ca|bao gom|ke ca|tat ca|moi|danh sach|nay)\b', '', query)
    # Single-role and negative filters must not expand into a complete roster.
    if not scope and ('khong tinh' in query and 'khong tinh giang vien huong dan' not in query
            or 'leader' in query and 'member' not in query
            or 'member' in query and 'leader' not in query
            or 'truong nhom' in query and 'thanh vien' not in query
            or 'nhung ai la thanh vien' in query and 'truong nhom' not in query):
        return [], False
    if scope or (not roster.strip() and re.search(r'\b(thanh vien|nhom|leader|member)\b', query)
                 and ('nhung ai' in query or 'ho ten' in query)):
        names = [i for i, k in enumerate(labels) if k in _NAME_HEADERS]
        roles = [i for i, k in enumerate(labels) if k in _ROLE_HEADERS]
        if len(names) == len(roles) == 1:
            return sorted(names + roles), True
    return _columns([_HEADERS.get(k, k) for k in labels], query), False


@dataclass(frozen=True)
class TableRow:
    hit: object
    heading: str
    parts: tuple  # Original cells, for a literal citation.
    cells: tuple  # (label, value) under the column names.
    lettered: bool = False  # "Cột A: …" cells, named by the line above them or not at all.
    named: bool = True


def _table_rows(hits):
    """Rows of every table with their column names, in document order.

    Files indexed before headers were recognised hold "Cột A: Full Name | Cột B: Role" above rows with the same letters:
    that line names the columns of the rows directly below it, also when they continue in the next chunk."""
    names, place = {}, None
    for hit in sorted(hits, key=lambda item: (str(item.document_id), item.chunk_index)):
        lines = hit.content.splitlines()
        heading = lines[0] if hit.content.startswith('[') else ''
        if place != (hit.document_id, heading, hit.chunk_index - 1):
            names = {}
        place = (hit.document_id, heading, hit.chunk_index)
        for line in lines[1:] if heading else lines:
            parts = tuple(line.split(' | '))
            cells = [part.partition(': ') for part in parts]
            if len(parts) < 2 or not all(separator and value for _, separator, value in cells):
                names = {}
                continue
            if all(re.fullmatch(r'Cột [A-Z]+', key) for key, _, _ in cells):
                if not names and header_candidate(Row(tuple(
                        Span(i, 1, value) for i, (_, _, value) in enumerate(cells)), False)):
                    names = {key: value for key, _, value in cells}
                    continue
                if names and all(key in names for key, _, _ in cells):
                    yield TableRow(hit, heading, parts, tuple((names[key], value) for key, _, value in cells), True)
                else:
                    yield TableRow(hit, heading, parts, tuple((key, value) for key, _, value in cells), True, False)
                continue
            names = {}
            yield TableRow(hit, heading, parts, tuple((key, value) for key, _, value in cells))


_PERSON = (
    re.compile(r'(?:(?:hay )?cho (?:toi|minh|em) biet )?(.+?) (?:la ai|la nguoi nao|(?:giu|co|lam|dam nhan) (?:vai tro|chuc vu) (?:gi|nao))'
               r'(?: (?:trong|cua|theo) (?:tai lieu|bao cao|van ban|nhom|du an|bang)(?: nay)?)?(?: (?:vay|the|nhi|a))?'),
    re.compile(r'(?:vai tro|chuc vu) cua (.+?)(?: la gi)?'
               r'(?: (?:trong|theo) (?:tai lieu|bao cao|van ban|nhom|du an|bang)(?: nay)?)?'),
)
_TITLES = r'(?:anh|chi|ong|ba|ban|thay|co|em) '


def _short_text(value):
    return 0 < len(value) <= 200 and value != '[trống]'


def person_passages(hits, question):
    """"X là ai": the name and role of that person's row, never the contact details beside them."""
    query = fold(question)
    asked = next((match[1] for match in (pattern.fullmatch(query) for pattern in _PERSON) if match), '')
    wanted = [name for name in (asked, re.sub('^' + _TITLES, '', asked)) if 2 <= len(name.split()) <= 7]
    if not wanted:
        return ()
    people = []
    for row in _table_rows(hits):
        labels = [fold(label) for label, _ in row.cells]
        name = [i for i, label in enumerate(labels) if label in _NAME_HEADERS]
        role = [i for i, label in enumerate(labels) if label in _ROLE_HEADERS]
        # The citation is one contiguous piece of the row: the two cells must be neighbours.
        if len(name) == len(role) == 1 and abs(name[0] - role[0]) == 1:
            person, title = row.cells[name[0]][1], row.cells[role[0]][1]
            if _short_text(person) and _short_text(title):
                people.append((fold(person), person, title, row, min(name[0], role[0])))
    for name in wanted:
        found = [item for item in people if item[0] == name] or [item for item in people if item[0].endswith(' ' + name)]
        if not found:
            continue
        if len({person.casefold() for _, person, _, _, _ in found}) > 1:
            # Names that differ only by accents or by family name are different people.
            found = [item for item in found if item[1].casefold() in question.casefold()]
            if len({person.casefold() for _, person, _, _, _ in found}) != 1:
                return ()
        rows = {}
        for _, person, title, row, start in found:
            title = 'người hướng dẫn' if fold(title) == 'supervisor' else _ROLES.get(fold(title), title)
            rows.setdefault((row.hit.document_id, fold(title)),
                            (EvidenceQuote(row.hit, ' | '.join(row.parts[start:start + 2])), f'{person} – {title}.'))
        return tuple(rows.values())
    return ()


def _section(hit):
    header = hit.content.partition('\n')[0]
    if not (header.startswith('[') and header.endswith(']')):
        return ''
    title = fold(header[1:-1].split(' › ')[-1])
    return re.sub(r'^(?:(?:muc|phan|chuong|dieu) )?\d+ ', '', title)


def _named_section(hits, name):
    scoped = [hit for hit in hits if _section(hit) == name]
    paths = {(hit.document_id, hit.content.partition('\n')[0]) for hit in scoped}
    return scoped if len(paths) == 1 else []


def _monthly_row(hits, query):
    """Require the period, table subject and row key to account for the whole question."""
    period = re.search(r'\bthang (0?[1-9]|1[012]) (?:nam )?(\d{4})\b', query)
    if not period or 'bao nhieu' not in query:
        return ()
    suffix = rf'(.+) thang 0?{int(period[1])} (?:nam )?{period[2]}'
    remaining = ' '.join((query[:period.start()] + ' ' + query[period.end():]).split())
    found = []
    for hit in hits:
        heading = re.fullmatch(suffix, _section(hit))
        if not heading:
            continue
        for line in hit.content.splitlines():
            cells = [part.partition(': ') for part in line.split(' | ')]
            if len(cells) < 2 or not all(sep and value.isdigit() for _, sep, value in cells[1:]):
                continue
            key = fold(cells[0][2])
            subject = heading[1]
            if not key or not re.search(r'\b' + re.escape(key) + r'\b', remaining):
                continue
            tail = re.sub(r'\b' + re.escape(key) + r'\b', '', remaining, count=1)
            tail, count = re.subn(r'\b' + re.escape(subject) + r'\b', '', tail, count=1)
            if not count:
                continue
            tail = ' '.join(tail.split())
            labels = [fold(label) for label, _, _ in cells[1:]]
            if len(set(labels)) != len(labels) or not all(labels):
                continue
            fields = ' va '.join(label for label in labels if label != 'tong so')
            if tail in {'co bao nhieu ' + fields, 'cuoi co bao nhieu moi loai'} or (
                tail == 'co tong cong bao nhieu' and 'tong so' in labels
            ):
                found.append((EvidenceQuote(hit, line), line))
    return tuple(found) if len(found) == 1 else ()


def role_followup(question, previous):
    follow = re.fullmatch(r'(?:the |con |vay )?(.+?) (ban|nhom|to|phong) do la ai', fold(question))
    prior = re.fullmatch(r'ai (?:lam |la )?.+? (?:o|tai|cua|trong) (.+)', fold(previous or ''))
    if follow and prior and prior[1].startswith(follow[2] + ' '):
        return follow[1] + ' ' + follow[2], prior[1]
    return None


def _role_lookup(hits, query, previous):
    attribute = re.fullmatch(r'(.+) co ai phu trach (.+)', query)
    match = re.fullmatch(r'ai (?:lam |la )?(.+?) (?:o|tai|cua|trong) (.+)', query)
    if attribute:
        section = attribute[1]
    elif match:
        role, section = match.groups()
    else:
        follow = role_followup(query, previous)
        if not follow:
            return ()
        role, section = follow
    matches = []
    for hit in _named_section(hits, section):
        for line in hit.content.splitlines():
            cells = [part.partition(': ') for part in line.split(' | ')]
            name = cells[0][2].strip()
            if fold(cells[0][0]) not in {'ho ten', 'ho va ten', 'full name'} or not name or name == '[trống]':
                continue
            if len(cells) < 2 or fold(cells[1][0]) not in {'chuc vu', 'vai tro', 'role', 'position'}:
                continue
            if attribute:
                if (len(cells) != 3 or fold(cells[2][0]) not in {'chuyen mon', 'nhiem vu', 'linh vuc', 'phu trach'}
                        or fold(cells[2][0] + ' ' + cells[2][2]) != attribute[2]):
                    continue
                matches.append((EvidenceQuote(hit, line), line))
            elif fold(cells[1][2]) == role:
                quote = ' | '.join(line.split(' | ')[:2])
                matches.append((EvidenceQuote(hit, quote), f'{name} – {cells[1][2]}.'))
    return tuple(matches) if len(matches) == 1 else ()


def _quantity_row(hits, query):
    """Match one coded location and item in a three-column inventory table."""
    request = re.fullmatch(r'(.+?) ([a-z]+\d+) co bao nhieu (.+)', query)
    if not request:
        return ()
    label, code, item = request.groups()
    rows = {}
    for hit in hits:
        # A header from another chunk cannot establish the meaning of column C.
        valid_header = False
        for line in hit.content.splitlines():
            row = re.fullmatch(r'Cột A: (.+?) \| Cột B: (.+?) \| Cột C: ([^|]+)', line)
            if not row:
                valid_header = False
                continue
            key, name, amount = row.groups()
            if fold(amount) == 'so luong':
                valid_header = fold(key) == label and fold(name) in {
                    'thiet bi', 'vat tu', 'san pham', 'mat hang', 'hang hoa', 'dung cu'}
                continue
            if key.casefold() != code or fold(name) != item:
                continue
            if not valid_header or not re.fullmatch(r'\d+(?: [^\W\d_]+)?', amount):
                return ()
            rows[hit.document_id, line] = (EvidenceQuote(hit, line), f'{key} · {name}: {amount}.')
    return tuple(rows.values()) if len(rows) == 1 else ()


def table_passages(hits, question, previous=None):
    if not list_request(question):
        query = fold(question)
        return _quantity_row(hits, query) or _monthly_row(hits, query) or _role_lookup(hits, query, previous)
    query = fold(question)
    if leading_section(question):
        query = fold(question.partition(',')[2])
    scoped = re.fullmatch(r'(.+?) cua (?:(\d{1,4}|mot|hai|ba|bon|nam|sau|bay|tam|chin|muoi) nguoi trong )?(.+)', query)
    expected = None
    section_hits = _named_section(hits, scoped[3]) if scoped else []
    if section_hits:
        hits = section_hits
        query = scoped[1]
        if scoped[2]:
            counts = 'khong mot hai ba bon nam sau bay tam chin muoi'.split()
            expected = int(scoped[2]) if scoped[2].isdigit() else counts.index(scoped[2])
    scope = roster_request(query)
    rows = []
    schema, lettered = None, False
    projections = {}
    for row in _table_rows(hits):
        hit, cells = row.hit, row.cells
        if not row.named and lettered and schema[:2] == (hit.document_id, row.heading) and len(schema[2]) == len(cells):
            # Rows of the same table whose header is out of reach: a shorter list would look complete.
            return ()
        labels = tuple(fold(key) for key, _ in cells)
        if labels not in projections:
            projections[labels] = _projection(labels, query, scope)
        indices, team = projections[labels]
        if not indices:
            continue
        # The citation must be a contiguous substring with no unrequested fields.
        if indices[-1] - indices[0] + 1 != len(indices):
            return ()
        identity = (hit.document_id, row.heading, labels)
        if schema and schema != identity:
            return ()
        schema, lettered = identity, row.lettered
        values = [cells[i][1] for i in indices]
        if not all(_short_text(value) for value in values):
            return ()
        if team:
            role = int(labels[indices[1]] in _ROLE_HEADERS)
            title = _ROLES.get(fold(values[role]), values[role])
            if fold(title) not in {'truong nhom', 'thanh vien', 'giang vien huong dan', 'co van'}:
                return ()
            if scope and scope != 'team':
                if fold(title) != scope:
                    continue
            elif fold(title) in {'giang vien huong dan', 'co van'} and (
                'khong tinh' in query or ('tung nguoi' not in query and 'moi nguoi' not in query
                and 'giang vien huong dan' not in query)
            ):
                continue
            if values[role].casefold() == 'supervisor' and 'giang vien' not in query:
                title = 'người hướng dẫn'
            display = f'{values[1-role]} – {title}.'
        else:
            display = ', '.join(f'{_HEADERS.get(labels[i], cells[i][0])}: {cells[i][1]}' for i in indices) + '.'
        excerpt = ' | '.join(row.parts[i] for i in indices)
        if rows and rows[-1][0].hit is not hit and rows[-1][0].quote == excerpt:
            continue
        rows.append((EvidenceQuote(hit, excerpt), display))
    return tuple(rows) if expected is None or len(rows) == expected else ()


_MEASURES = {
    'power': 'công suất', 'mass': 'khối lượng', 'weight': 'trọng lượng',
    'length': 'chiều dài', 'width': 'chiều rộng', 'height': 'chiều cao',
    'temperature': 'nhiệt độ', 'voltage': 'điện áp',
}


def measurement_row(hits, question):
    """Bind named measurements to the requested device, never a preceding example."""
    target = re.split(r'(?<=[.!?])\s+', question.strip())[-1].casefold()
    if re.search(r'\b(?:so sánh|chênh lệch|tổng|trung bình|cao nhất|thấp nhất)\b', question, re.I):
        return ()
    fields = {name for name in _MEASURES.values() if name in target}
    if len(fields) < 2:
        return ()
    # A named device and explicit physical quantities are sufficient even if
    # the user does not know that the document presents them in a table.
    if 'bảng' not in target and (not re.search(r'\b(?:bao nhiêu|thiết bị|thông số)\b', target)
            or re.search(r'\b(?:vì sao|tại sao|giải thích|tính|giá|chi phí|tỷ lệ|quy đổi|hơn|kém|nếu|chỉ|trừ)\b', target)):
        return ()
    results = {}
    for hit in hits:
        header = {}
        for line in hit.content.splitlines():
            cells = re.findall(r'(?:^| \| )Cột ([A-Z]+): ([^|]+?)(?= \||$)', line)
            if not cells or len(dict(cells)) != len(cells) or cells[0][0] != 'A':
                header = {}
                continue
            name = cells[0][1]
            if name.casefold() in {'device', 'model', 'product', 'thiết bị', 'sản phẩm'}:
                header = {}
                for key, label in cells[1:]:
                    m = re.fullmatch(r'(.+?) \((mW|W|kW|kg|g|m|cm|mm|V|°C)\)', label)
                    if m:
                        field = _MEASURES.get(m[1].lower(), m[1].lower())
                        if field in fields:
                            header[key] = field, m[2]
                continue
            if not header or not re.search(rf'\b{re.escape(name.casefold())}\b', target):
                continue
            values = dict(cells)
            if (len(header) != len(fields) or {f for f, _ in header.values()} != fields
                    or not all(re.fullmatch(r'-?\d+(?:[.,]\d+)?', values.get(k, '')) for k in header)):
                return ()
            rendered = '; '.join(f'{field}: {values[k]} {unit}' for k, (field, unit) in header.items())
            results[line, rendered] = EvidenceQuote(hit, line), f'Thiết bị {name} — {rendered}.'
    return tuple(results.values()) if len(results) == 1 else ()


def parallel_measurements(hits, question, selected):
    """Require a unique complete row for the same item in every selected file."""
    rows = []
    lookup = re.sub(r'\bso sánh\b', '', question, flags=re.I)
    for identity in selected:
        found = measurement_row((h for h in hits if h.external_document_id == identity), lookup)
        if not found:
            return ()
        rows.extend(found)
    if len({text.partition(' — ')[0].casefold() for _, text in rows}) != 1:
        return ()
    return tuple(rows)
