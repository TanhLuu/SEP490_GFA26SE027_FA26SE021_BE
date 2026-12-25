"""Who holds a role, read from a table of people instead of guessed by the model.

"Nhóm trưởng là ai" must find the row "Lưu Tiến Anh | Leader": the role may be named in another language or word order, and
a small model picks a neighbouring row or a person whose name merely looks like the question.
"""
import re

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.grounded_reader import TITLE_WORDS, named_person, other_language
from app.features.assistant.table_evidence import _table_rows, fold

# Names of one role in Vietnamese and English documents. The first one is shown to the member.
_ROLES = tuple(tuple(line.split(', ')) for line in (
    'trưởng nhóm, nhóm trưởng, người đứng đầu nhóm, người lãnh đạo nhóm, người quản lý nhóm, người phụ trách nhóm, người điều hành nhóm, người dẫn dắt nhóm, leader, team leader, group leader, project leader, team lead',
    'phó nhóm, nhóm phó, phó trưởng nhóm, deputy leader, vice leader, co leader',
    'thành viên, member, team member, group member',
    'người hướng dẫn, giảng viên hướng dẫn, giáo viên hướng dẫn, thầy hướng dẫn, cô hướng dẫn, thầy cô hướng dẫn, supervisor, academic supervisor, instructor',
    'cố vấn, advisor, adviser',
    'chủ tịch, chủ tịch hội, người đứng đầu hội, người đứng đầu hiệp hội, chairman, chairperson, chairwoman, chair, president',
    'phó chủ tịch, vice chairman, vice chairperson, vice chair, vice president, deputy chairman',
    'tổng thư ký, secretary general, general secretary',
    'phó tổng thư ký, deputy secretary general, deputy general secretary',
    'thư ký, secretary',
    'thủ quỹ, người giữ quỹ, người quản lý quỹ, treasurer',
    'kế toán trưởng, trưởng phòng kế toán, người phụ trách kế toán, chief accountant, head of accounting',
    'kế toán, kế toán viên, nhân viên kế toán, accountant',
    'tổng giám đốc, giám đốc điều hành, general director, executive director, chief executive officer, ceo',
    'giám đốc, director',
    'phó giám đốc, deputy director, vice director',
    'quản lý dự án, trưởng dự án, người quản lý dự án, project manager, pm',
    'chánh văn phòng, người phụ trách văn phòng, trưởng văn phòng, chief of office, head of office, office manager',
    'kiểm thử viên, người kiểm thử, nhân viên kiểm thử, tester, qa',
    'lập trình viên, nhà phát triển, developer, software developer, programmer',
    'phân tích nghiệp vụ, chuyên viên phân tích nghiệp vụ, nhân viên phân tích nghiệp vụ, business analyst, ba',
    'điều phối viên, người điều phối, coordinator',
    'ủy viên, uỷ viên, committee member',
    'trưởng ban kiểm soát, trưởng ban kiểm tra, head of supervisory board, head of the supervisory board, chief supervisor',
    'trưởng ban truyền thông, head of communications, communications manager, head of media',
    'trưởng ban đối ngoại, head of external relations, head of foreign affairs',
    'trưởng ban hội viên, head of membership, membership manager',
    'trưởng ban tài chính, head of finance, finance manager, chief financial officer, cfo',
    'trưởng ban sự kiện, head of events, event manager',
    'cố vấn pháp lý, cố vấn pháp luật, legal advisor, legal adviser, legal counsel',
    'giảng viên phản biện, giáo viên phản biện, người phản biện, reviewer',
    'hiệu trưởng, principal, rector',
))
_KNOWN = {fold(name): index for index, names in enumerate(_ROLES) for name in names}
_MEMBERS = {_KNOWN[name] for name in ('thanh vien', 'truong nhom', 'pho nhom')}
_NAME_LABELS = {'ho ten', 'ho va ten', 'full name', 'name', 'ten', 'thanh vien', 'nhan su'}
_ROLE_LABELS = {'role', 'vai tro', 'chuc vu', 'position', 'chuc danh', 'title', 'vi tri'}
# Heads a field: "người phụ trách truyền thông" is the "Trưởng ban truyền thông", not a member or the deputy.
_HEAD = re.compile(r'(?:truong|chanh|giam doc|quan ly|phu trach|dieu phoi|chu nhiem|head|manager|director|chief|lead)\b')

_SOURCE = re.compile(r'\b(?:(?:trong|theo|o|tu|dua vao|can cu(?: vao)?) )?(?:cac )?(?:tai lieu|bao cao|van ban|danh sach|bang|file|report ?\d*)(?: (?:nay|do|tren|nhan su))*\b')
_NOW = re.compile(r'\b(?:hien nay|hien tai|hien gio|bay gio|hien|dang)\b')
_OPENING = re.compile(r'^(?:(?:cho (?:toi|minh|em)(?: hoi| biet)*|cho (?:hoi|biet)|xin(?: hoi| cho(?: toi| minh| em)? biet)?|vui long(?: cho biet)?|lam on|ban oi|hay|biet|hoi|thi|vay|the|a) )+')
_CLOSING = re.compile(r'(?: (?:vay|the|nhi|a|ha|nhe|day|ay|z))+$')
_BODY = r'(?:(?:hiep )?hoi|nhom|du an|de tai|do an|doi|cong ty|don vi|to chuc|nha truong|cau lac bo|clb)(?: (?:nay|do|minh|ta|chung ta))?'
_SCOPE = re.compile(rf' (?:(?:cua|trong|o|tai|lam|thuc hien) )?{_BODY}$')
# "Hai thầy hướng dẫn", "các thành viên", "tất cả những người hướng dẫn": how many are meant says nothing about the role.
_SEVERAL = re.compile(r'^(?:(?:tat ca|toan bo|ca|cac|nhung|moi|hai|ba|bon|nam|sau|bay|tam|chin|muoi|\d+) (?:vi )?)+')
_WHO = tuple(map(re.compile, (
    rf'(?:{_BODY} )?(?:do |thi |co )?(?:nhung )?ai (?:la|lam|giu(?: chuc(?: vu)?| vai tro)?|dam nhan(?: chuc(?: vu)?| vai tro)?|dung vai(?: tro)?|nam chuc(?: vu)?) (?P<role>.+)',
    r'(?:do |co )?(?:nhung )?ai (?P<verb>huong dan|dung dau|lanh dao|phu trach|quan ly|dieu phoi|giu|lo) (?P<what>.+)',
    r'(?P<what>.+?) (?:do )?ai (?P<verb>huong dan|dung dau|lanh dao|phu trach|quan ly|dieu phoi)',
    r'(?P<role>.+?) (?:la|gom(?: co)?|do) (?:nhung )?(?:ai|nguoi nao)',
    r'(?P<role>.+?)(?: co)? ten(?: la)? (?:gi|chi)',
    r'(?:ho va ten|ho ten|ten) (?:cua )?(?P<role>.+?)(?: la (?:gi|ai))?',
    r'(?:liet ke|ke|neu|ghi|doc)(?: (?:ra|lai|giup|day du|du))* (?:(?:ho va ten|ho ten|ten) (?:cua )?)?(?P<role>.+)',
)))
_COUNT = re.compile(rf'(?:{_BODY} )?(?:co )?(?:tong cong )?(?:may|bao nhieu) (?:nguoi (?:la |lam )|vi )?(?P<role>.+)')
_IS = r'(?: (?:co phai|dung|phai|chu))?'
_VERDICT = re.compile(rf'(?:co phai )?(?:(?:la|lam|giu chuc(?: vu)?|giu vai tro) )?(?P<role>.+?){_IS}(?: la)?{_IS}(?: (?:khong|ko|k|ha|a))?')
# A post and its field: "trưởng ban đối ngoại", "cố vấn pháp lý", "giảng viên phản biện".
_POST = re.compile(r'(?P<post>(?:pho )?(?:truong|chu nhiem|giam doc)(?: (?:ban|phong|bo phan|nhom|khoi))?|pho (?:ban|phong)|co van|nguoi (?:phu trach|quan ly|lo|dieu phoi)'
                   r'|(?:pho )?(?:chu tich|tong thu ky|thu ky)|uy vien|giang vien|giao vien) (?:(?:mang|cong tac|viec|phan|linh vuc|bo phan|khau|ban|phong) )?(?P<field>.+)')


def role_key(name):
    """The role a name stands for: a number for a known one, else the folded name itself."""
    text = re.sub(r'^(?:nguoi )?(?:giu chuc|lam|dam nhan) ', '', fold(name))
    return _KNOWN.get(text, text)


def _plain(question):
    text = _NOW.sub(' ', _SOURCE.sub(' ', fold(question)))
    return _CLOSING.sub('', _OPENING.sub('', ' '.join(text.split())))


def _candidates(role, text, people):
    """The role as asked, then without what it belongs to: "thủ quỹ của nhóm" asks for the "thủ quỹ"."""
    while role:
        yield role
        if f'nguoi {role}' in _KNOWN:
            yield f'nguoi {role}'
        shorter = _SCOPE.sub('', role)
        if shorter == role:
            # "của dự án BizConnect": a name the document writes, but not in the list, where it would tell people apart.
            whose = re.fullmatch(rf'(.+?) (?:cua|trong|o|tai) (?:{_BODY} )?([^\d ][^\d]{{3,}})', role)
            listed = ' '.join(f" {fold(' '.join(value for _, value in row.cells))} " for _, _, row, _ in people)
            shorter = whose[1] if whose and f' {whose[2]} ' in text and f' {whose[2]} ' not in listed else ''
        role = shorter


def _asked_role(question, text, people):
    """(folded names of the role, wants a count) of a question that asks only who holds a role."""
    query = _plain(question)
    counted = _COUNT.fullmatch(query)
    match = counted or next((found for found in (pattern.fullmatch(query) for pattern in _WHO) if found), None)
    if not match:
        return (), False
    asked = match.groupdict()
    role = asked.get('role') or f"nguoi {asked['verb']} {asked['what']}"
    if re.search(r'\b(?:ai|gi|nao|may|bao nhieu|khi nao|o dau)\b', role) or len(role.split()) > 10:
        return (), False  # More than one question.
    names, meant = tuple(_candidates(role, text, people)), _SEVERAL.sub('', role)
    if meant != role and not any(name in _KNOWN for name in names):
        names = tuple(_candidates(meant, text, people))
    return names, bool(counted)


def _people(hits):
    """(name, role, row, position of the first of the two cells) for every row of a table of people."""
    for row in _table_rows(hits):
        labels = [fold(label) for label, _ in row.cells]
        name = [i for i, label in enumerate(labels) if label in _NAME_LABELS]
        role = [i for i, label in enumerate(labels) if label in _ROLE_LABELS]
        # The citation is one contiguous piece of the row and never shows the contact details beside it.
        if len(name) == len(role) == 1:
            person, title = row.cells[name[0]][1].strip(), row.cells[role[0]][1].strip()
            if 0 < len(person) <= 80 and 0 < len(title) <= 80 and person != '[trống]' != title:
                # With other columns between the two, the cell with the name alone is cited (written as -1 - its place).
                yield person, title, row, min(name[0], role[0]) if abs(name[0] - role[0]) == 1 else -1 - name[0]


def _keys(title):
    """"Leader, Developer" holds two roles."""
    return {role_key(part) for part in (title, *re.split(r'\s*(?:[,;/&+]|\bkiêm\b|\bvà\b|\band\b)\s*', title)) if part.strip()}


def _holds(names, title):
    keys = _keys(title)
    if any(role_key(name) in keys for name in names):
        return True
    field = next((found['field'] for name in names if name.startswith('nguoi ') and (found := _POST.fullmatch(name))), None)
    return bool(field and (role_key(f'truong ban {field}') in keys or _HEAD.match(fold(title)) and re.search(rf'\b{re.escape(field)}$', fold(title))))


def _shown(title):
    """The title as written, or its Vietnamese name when the document is in another language."""
    key = role_key(title)
    return _ROLES[key][0] if isinstance(key, int) and other_language(title) else title


def _quote(row, start):
    return EvidenceQuote(row.hit, ' | '.join(row.parts[start:start + 2]) if start >= 0 else row.parts[-1 - start])


def _absent(names, people, text):
    """The document lists its people with their posts, and neither the list nor the text knows this one."""
    known = [form for name in names if name in _KNOWN for form in _ROLES[_KNOWN[name]]]
    posts = [found for name in names if (found := _POST.fullmatch(name))]
    if not known and not posts or any(f' {fold(form)} ' in text for form in known):
        return False
    for found in posts:
        # "Phụ trách truyền thông" may be the "trưởng ban truyền thông", and so may a title the server does not understand.
        if f" {' '.join(found['field'].split()[-2:])} " in text or any(
                _perhaps(found['post'], title) or other_language(title) and not (known and all(isinstance(key, int) for key in _keys(title)))
                for _, title, _, _ in people):
            return False
    return True


def _perhaps(post, title):
    """"Chủ tịch HĐQT" may be the "chủ tịch hội đồng quản trị"; "giảng viên hướng dẫn" is not the "giảng viên phản biện"."""
    return f' {post} ' in f' {fold(title)} ' and all(word.isupper() for word in re.findall(r'[^\W_]+', title) if fold(word) not in post.split())


def another_post(hits, question, answer):
    """The model names someone for "trưởng ban kiểm soát", but the document knows that person only as the holder of another post."""
    people = list(_people(hits))
    text = ''.join(f' {fold(hit.content)} ' for hit in hits)
    names, _ = _asked_role(question, text, people) if len(people) > 1 else ((), False)
    if not any(_POST.fullmatch(name) and not name.startswith('nguoi ') for name in names):
        return False
    said, rows = f' {fold(answer)} ', [fold(person) for person, _, _, _ in people]
    named = [(fold(person), title) for person, title, _, _ in people if f' {fold(person)} ' in said]
    return bool(named) and all(
        not _holds(names, title) and all(isinstance(key, int) for key in _keys(title)) and text.count(f' {person} ') <= rows.count(person)
        for person, title in named)


def right_posts(hits, answer):
    """"Nguyễn Văn Bình, Giám đốc" for the "Supervisor" of the list: a post the model made up is replaced by the one in the row."""
    titles = {}
    for person, title, _, _ in _people(hits):
        titles.setdefault(person, set()).add(title)
    names = sorted(titles, key=len, reverse=True)
    if not names:
        return answer
    posts = '|'.join(sorted((re.escape(name) for names in _ROLES for name in names if len(name) > 2), key=len, reverse=True))
    said = re.compile(rf"(?P<name>{'|'.join(map(re.escape, names))})(?P<between>\s*(?:[,:(–-]|là)\s*(?:một )?)(?P<post>{posts})(?![^\W_])", re.I)

    def corrected(match):
        own = titles.get(match['name'], ())
        if len(own) != 1 or _holds((fold(match['post']),), next(iter(own))):
            return match[0]
        return f"{match['name']}{match['between']}{_shown(next(iter(own)))}"
    return said.sub(corrected, answer)


def role_sections(hits, question):
    """Sections per document answering who holds a role, or whether a person does. None leaves it to the reader."""
    people = list(_people(hits))
    if len(people) < 2:
        return None
    documents = {}
    for item in people:
        documents.setdefault(item[2].hit.document_id, []).append(item)
    text = ''.join(f' {fold(hit.content)} ' for hit in hits)
    names, counted = _asked_role(question, text, people)
    if not names:
        return _verdict(question, documents, text)
    # The leader is one of the members: "thành viên nhóm gồm những ai" lists everybody with their role.
    member = any(role_key(name) == _KNOWN['thanh vien'] for name in names)
    found = {document: list({(person, title): (person, title, row, start) for person, title, row, start in rows
                             if _holds(names, title) or member and _keys(title) & _MEMBERS}.values())
             for document, rows in documents.items()}
    for document, rows in found.items():
        # "Giám đốc điều hành" beside a "Tổng giám đốc": the title written exactly as asked.
        found[document] = not member and [item for item in rows if fold(item[1]) == names[0]] or rows
    if not any(found.values()):
        if not counted and _absent(names, people, text):
            raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
        return None
    if counted and member:
        return None  # Whether the leader is counted as a member is a matter of wording.
    sections = []
    for rows in found.values():
        if rows and len(rows) <= 12:
            answer = (f"Có {len(rows)} người: {', '.join(person for person, _, _, _ in rows)}." if counted else
                      '\n'.join(f'{person} – {_shown(title)}.' for person, title, _, _ in rows))
            sections.append((rows[0][2].hit, answer, [_quote(row, start) for _, _, row, start in rows]))
    return sections or None


def _verdict(question, documents, text):
    """"Hữu Kha là nhóm trưởng đúng không": compared with the row of that person."""
    if len(documents) != 1 or not re.search(r'\b(?:khong|ko|k|ha|a|phai|dung)$', fold(question)):
        return None
    rows = next(iter(documents.values()))
    asked = [(place, item) for item in rows if (place := named_person(question, item[0].split()))]
    if len({item[0] for _, item in asked}) != 1:
        return None
    (first, last), (person, title, row, start) = asked[0]
    spoken = re.findall(r'[^\W_]+', question)
    before = spoken[:first - 1] if first and fold(spoken[first - 1]) in TITLE_WORDS else spoken[:first]
    match = _VERDICT.fullmatch(_plain(' '.join(before + spoken[last:])))
    names = tuple(_candidates(match['role'], text, rows)) if match else ()
    if not any(name in _KNOWN or any(name in map(str, _keys(other)) for _, other, _, _ in rows) for name in names) and not _absent(names, rows, text):
        return None
    if any(_holds(names, item[1]) for _, item in asked):
        return [(row.hit, f'Đúng. {person} – {_shown(title)}.', [_quote(row, start)])]
    holders = [item for item in rows if _holds(names, item[1])][:3]
    if not holders and not all(isinstance(key, int) for key in _keys(title)):
        return None  # A title the server does not know may be the same role in other words.
    answer = f'Không đúng. {person} – {_shown(title)}.' + ''.join(
        f" {other} {'mới là' if len(holders) == 1 else '–'} {_shown(role)}." for other, role, _, _ in holders)
    return [(row.hit, answer, [_quote(row, start), *(_quote(line, place) for _, _, line, place in holders)])]
