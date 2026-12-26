"""Questions about the document itself: which parts it has, what its subject is called, which systems it learns from.

The headings answer them. A small model sees only a few passages, so it lists the two parts it happens to read, or one of the
two systems. Nothing here depends on the subject of a document; a question that asks for anything more is left to the reader.
"""
import re
import unicodedata

from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.document_sections import section_text
from app.features.assistant.numbered_sections import (
    _ASKING, _KINDS, _heading, _named, _outline, _path, caption, document_reference, scoped_hits, section_question)
from app.features.assistant.table_evidence import fold

_MAX_LINES = 45
_MAX_QUOTES = 16  # For one document.
_ANSWER_QUOTES = 32  # The back end accepts no more in one answer.
_LEAD_CHARS = 140  # "Theo “…”: Tài liệu có 7 phần chính:"
_PART = r'(?:phan|chuong|muc lon|muc nho|de muc|tieu muc|muc|dieu|bai|noi dung chinh|section|chapter)'
_LISTING = (
    re.compile(rf'\b(?:nhung|cac|may|bao nhieu|tat ca cac|toan bo cac|ten cac|day du cac) (?P<kind>{_PART})(?: (?:chinh|lon|nho|con))?(?: (?:nao|gi))?\b(?! (?:mem|cung|tram|thuong|loi|viec)\b)'),
    re.compile(r'\b(?P<kind>muc luc|cau truc|bo cuc|dan y|de cuong)\b'),
    re.compile(rf'\b(?P<kind>{_PART}) (?:nao|gi)\b'),
)
_PLAIN = _ASKING | set('may bao nhieu tat bao cao day du phan muc chinh lon nho con duoc chia lam nay ten tung ke het neu'.split())
_WHOLE = re.compile(r'\b(?:chia thanh|toan bo)\b')  # "thành" and "toàn" on their own would also pass "thanh toán".


def _label(text):
    return text.replace('“', '').replace('”', '')


def _tree(paths, depth, deepest):
    """Lines for the headings below `depth`, indented, each written once."""
    lines, seen = [], set()
    for path in paths:
        for level in range(depth + 1, min(len(path), deepest) + 1):
            if path[:level] not in seen:
                seen.add(path[:level])
                lines.append(f"{'  ' * (level - depth - 1)}- {_label(path[level - 1])}")
    return lines


def _fits(lines, room):
    return len(lines) <= _MAX_LINES and (room is None or sum(map(len, lines)) + len(lines) <= room)


def branch_outline(paths, depth, room=None):
    """The headings below one heading (depth 0: of the document), as deep as fits."""
    deepest = max(map(len, paths), default=0)
    for level in range(deepest, depth, -1):
        lines = _tree(paths, depth, level)
        if _fits(lines, room):
            return lines
    return []


def _first_headings(paths, depth, room):
    """The main headings that fit and how many more there are, when even those are too many."""
    lines = _tree(paths, depth, depth + 1)
    for count in range(len(lines) - 1, 0, -1):
        if _fits(shown := [*lines[:count], f'- … và {len(lines) - count} mục nữa'], room):
            return shown
    return []


def _headings(path):
    # A table whose first column is called "#" was once stored as the heading "| Risk | Impact".
    return tuple(label for label in path if not label.startswith('|'))


def outline_sections(hits, question, *, maximum=4000):
    """"Báo cáo có những phần nào", "phần II gồm những mục nào". None when the question asks for anything else."""
    text = document_reference(section_text(question))
    match = next((found for pattern in _LISTING if (found := pattern.search(text))), None)
    if not match or re.search(r'\b(?:noi|viet|de cap|quy dinh|trinh bay|lien quan) (?:ve|den|toi)\b', text):
        return None
    hits, rest = scoped_hits(question, hits, _WHOLE.sub(' ', text[:match.start()] + ' ' + text[match.end():]))
    inside = section_question(rest) if re.search(rf'\b(?:{"|".join(_KINDS)}) (?:\d|[ivx]+\b)', rest) else None
    if inside and (inside.clause or inside.point or len(inside.places) != 1 or inside.about - _PLAIN):
        return None
    if not inside and set(rest.split()) - _PLAIN:
        return None
    kind = match['kind'].split()[0]
    documents = {}
    for hit in hits:
        documents.setdefault(hit.document_id, []).append(hit)
    # Several documents share one answer, so each lists its main headings rather than one of them being left out.
    room, proofs = maximum // max(1, len(documents)) - _LEAD_CHARS, min(_MAX_QUOTES, _ANSWER_QUOTES // max(1, len(documents)))
    sections, listed = [], 0
    for rows in documents.values():
        above, branches = (), _outline(rows)
        if inside:
            keys = _named(branches, inside.places[0], inside.roman)
            if not keys or len(keys) != 1:
                continue
            above = _headings(keys[0][1])
        placed = [(path, hit) for hit in rows if (path := _headings(_path(hit)))[:len(above)] == above and len(path) > len(above)]
        if not inside and len({path[0] for path, _ in placed}) == 1 and len({path[1] for path, _ in placed if len(path) > 1}) > 1:
            # The title of the document, written as a heading, is not its only part.
            above = placed[0][0][:1]
            placed = [(path, hit) for path, hit in placed if len(path) > 1]
        paths = list(dict.fromkeys(path for path, _ in placed))
        lines = branch_outline(paths, len(above), room) or _first_headings(paths, len(above), room)
        if len(lines) < (1 if inside else 2):
            if not inside and len(documents) > 1:
                sections.append((rows[0], 'Tài liệu không chia thành các mục có tiêu đề.', []))
            continue
        top = list(dict.fromkeys(path[len(above)] for path in paths))
        same = [path for path in dict.fromkeys(path[:level] for path in paths for level in range(len(above) + 1, len(path) + 1))
                if (heading := _heading(path[-1])) and heading[0] == kind]
        if len(documents) > 5:
            # Too few sources are left for every heading; the marks tell that these are the document's own words.
            lines = [re.sub(r'^( *- )(?!… và )(.+)$', r'\1“\2”', line) for line in lines]
        name = f'“{_label(above[-1])}”' if inside else 'Tài liệu'
        what = f'{len(same)} {_KINDS[kind]}' if same and kind in _KINDS else f"{len(top)} {'mục' if inside else 'phần chính'}"
        # One line of proof per listed heading, the main ones first.
        first = {}
        for path, hit in placed:
            for level in range(len(above), len(path)):
                first.setdefault((level, path[level]), hit)
        quotes = [EvidenceQuote(hit, label) for (_, label), hit in sorted(first.items(), key=lambda item: item[0][0]) if label in hit.content][:proofs]
        if quotes:
            sections.append((quotes[0].hit, f'{name} có {what}:\n' + '\n'.join(lines), quotes))
            listed += 1
    return sections if listed else None


# ---- the name of the project in one language ----
_PROJECT = re.compile(r'\b(?:de tai|du an|do an|project|topic|luan van|khoa luan)\b')
_NAME_LABEL = re.compile(r'(?:(?:capstone |graduation )?(?:project|topic|thesis) (?:name|title)|ten (?:de tai|du an|do an|luan van|khoa luan)|de tai|title)(?: tieng (?:anh|viet)| english| vietnamese)?')
_ENGLISH, _VIETNAMESE = re.compile(r'\b(?:tieng anh|english)\b'), re.compile(r'\b(?:tieng viet|vietnamese)\b')
_NAMING = _PLAIN | set('ten name title goc bang dich sang day tat english vietnamese tieng anh viet va nghia chinh thuc'.split())
_ACCENTED = re.compile(r'[à-ỹđ]')


def name_sections(hits, question):
    """"Tên tiếng Anh của đề tài": the title as the document writes it. A translated title is no longer the title."""
    text = document_reference(section_text(question))
    asked = {language for language, pattern in (('en', _ENGLISH), ('vi', _VIETNAMESE)) if pattern.search(text)}
    subject = _PROJECT.search(text)
    # "Đề tài tiếng Anh viết như thế nào" asks for the name too.
    if not subject or not asked and not re.search(r'\b(?:ten|name|title)\b', text):
        return None
    hits, rest = scoped_hits(question, hits, _PROJECT.sub(' ', text))
    if set(rest.split()) - _NAMING:
        return None
    documents = {}
    for hit in hits:
        following = False
        for line in hit.content.splitlines():
            label, separator, value = re.sub(r'^[\s•*+-]+', '', line).partition(':')
            named = fold(label)
            known = bool(separator and ' | ' not in line and _NAME_LABEL.fullmatch(named))
            # "Vietnamese: …" directly below the name of the project.
            beside = bool(separator and following and re.fullmatch(r'(?:in |ten )?(?:tieng viet|tieng anh|vietnamese|english)(?: name)?', named))
            following = known or beside
            if (known or beside) and value.strip():
                language = ('en' if _ENGLISH.search(named) else 'vi' if _VIETNAMESE.search(named)
                            else 'vi' if _ACCENTED.search(unicodedata.normalize('NFC', value).lower()) else 'en')
                documents.setdefault(hit.document_id, {}).setdefault(language, []).append((value.strip(), EvidenceQuote(hit, line.strip())))
    what = {'project': 'dự án', 'topic': 'đề tài'}.get(subject.group(), None) or {
        'de tai': 'đề tài', 'du an': 'dự án', 'do an': 'đồ án', 'luan van': 'luận văn', 'khoa luan': 'khóa luận'}[subject.group()]
    sections = []
    for found in documents.values():
        if any(len({fold(value) for value, _ in values}) > 1 for values in found.values()) or not asked and len(found) < 2:
            continue
        chosen = [(language, *found[language][0]) for language in ('vi', 'en') if language in found and (not asked or language in asked)]
        if len(chosen) < len(asked) or not chosen:
            continue
        said = {'vi': 'tiếng Việt', 'en': 'tiếng Anh'}
        sections.append((chosen[0][2].hit, '\n'.join(f'Tên {said[language]} của {what}: “{_label(value)}”' for language, value, _ in chosen),
                         [quote for _, _, quote in chosen]))
    return sections or None


# ---- the code of the project or of its group ----
_CODE_OF = re.compile(r'\bma(?: so)?(?: cua)? (?P<what>nhom|de tai|du an|do an|luan van|khoa luan)\b|\b(?P<english>group|team|project|topic) (?:code|id)\b')
_CODE_LABEL = {
    'group': re.compile(r'(?:(?:capstone |project )?(?:group|team)|(?:ma(?: so)?|ten) nhom|nhom)(?: (?:name|code|id|no|number))?'),
    'project': re.compile(r'(?:(?:capstone |graduation )?(?:project|topic|thesis) (?:code|id|no|number)|ma(?: so)? (?:de tai|du an|do an|luan van|khoa luan))')}
_CODE_VALUE = re.compile(r'(?=\S*\d)(?=\S*[A-Za-z])[\w./-]{4,24}')


def code_sections(hits, question):
    """"Mã nhóm": the line "Group Name: GR26SE001". The reader took the code of the project, one line above."""
    text = document_reference(section_text(question))
    asked = _CODE_OF.search(text)
    if not asked:
        return None
    hits, rest = scoped_hits(question, hits, text[:asked.start()] + ' ' + text[asked.end():])
    if set(rest.split()) - _NAMING - {'cua', 'nhom', 'toi', 'chung', 'minh', 'em'}:
        return None
    kind = 'group' if (asked['what'] or asked['english']) in ('nhom', 'group', 'team') else 'project'
    documents = {}
    for hit in hits:
        for line in hit.content.splitlines():
            label, separator, value = re.sub(r'^[\s•*+-]+', '', line).partition(':')
            if separator and ' | ' not in line and _CODE_LABEL[kind].fullmatch(fold(label)) and _CODE_VALUE.fullmatch(value.strip()):
                documents.setdefault(hit.document_id, {}).setdefault(value.strip(), EvidenceQuote(hit, line.strip()))
    what = 'nhóm' if kind == 'group' else {'du an': 'dự án', 'do an': 'đồ án', 'luan van': 'luận văn', 'khoa luan': 'khóa luận'}.get(asked['what'], 'đề tài')
    return [(quote.hit, f'Mã {what} là {value}.', [quote]) for found in documents.values() if len(found) == 1 for value, quote in found.items()][:4] or None


# ---- the systems a project learns from ----
_THINGS = r'(?:chuong trinh|he thong|ung dung|app|nen tang|mo hinh|phan mem|san pham|trang web|website|web|giai phap|dich vu|doi thu(?: canh tranh)?|ben|noi)'
_LEARNING = re.compile(r'\b(?:tham khao|hoc theo|hoc hoi|hoc tap|hoc tu|hoc|lay cam hung|lay y tuong|dua tren|dua theo|dua vao|bat chuoc|mo phong|phong theo|lam theo|ke thua'
                       r'|giong|tuong tu|doi thu(?: canh tranh)?|canh tranh|hien co|da co san|khao sat)\b')
_TAKEN = re.compile(r'\b(?:tham khao|hoc|lay|ke thua|dua tren|dua theo|dua vao|bat chuoc|mo phong) (?:\w+ ){0,4}(?:gi|nao)\b')
_WHICH = re.compile(r'\b(?:nao|gi|dau|ai)\b')
_SIMILAR = re.compile(
    r'(?:(?:the |cac )?(?:existing|similar|related|comparable|competing|reference|benchmark(?:ed)?) (?:systems?|products?|solutions?|apps?|applications?|platforms?|software)'
    r'|competitors?(?: analysis)?|(?:cac |nhung |khao sat |phan tich )*(?:he thong|ung dung|san pham|nen tang|giai phap|phan mem)(?: va \w+ \w+)? (?:hien co|tuong tu|tham khao|lien quan|canh tranh|da co|tren thi truong)'
    r'|(?:cac |phan tich )?doi thu(?: canh tranh)?)')
_TAKES = re.compile(r'\b(?:inspiration|inspired|draws? on|adapts?|based on|learns? from|reference|lấy cảm hứng|tham khảo|học hỏi|kế thừa|dựa trên|áp dụng)\b', re.I)
_ABOUT_US = _PLAIN | set('cua theo tu dang da se tu nhung cac he thong ung dung app nen tang phan mem san pham nhom toi chung ta minh de tai du an do an duoc xay dung phat trien '
                         'lam ra thiet ke tren vao voi hien moi vay voi co ma nguoi canh tranh thi truong khac cach'.split())


def _proper_names(rows):
    """Words the document always writes with a capital letter."""
    capital, small = set(), set()
    for hit in rows:
        for word in re.findall(r'[^\W_]+', hit.content):
            (capital if word[0].isupper() else small).add(fold(word))
    return capital - small


def model_sections(hits, question):
    """"BizConnect đang học theo chương trình nào": every system of "3. Existing Systems", with what is taken from it."""
    if re.search(r'\bAI\b|\b[Tt]rí tuệ nhân tạo\b', question):  # The model behind the AI is another matter.
        return None
    text = document_reference(section_text(question))
    if not _LEARNING.search(text) or not _WHICH.search(text) or re.search(r'\b(?:vi sao|tai sao|khi nao|the nao|diem nao|cho nao|cai nao|(?:tai lieu|van ban|luat|nghi dinh|thong tu) nao|ai (?:tham khao|hoc|khao sat|lam))\b', text):
        return None
    hits, rest = scoped_hits(question, hits, re.sub(rf'\b{_THINGS}\b', ' ', _WHICH.sub(' ', _LEARNING.sub(' ', text))))
    named = set(rest.split()) - _ABOUT_US
    documents = {}
    for hit in hits:
        documents.setdefault(hit.document_id, []).append(hit)
    sections = []
    for rows in documents.values():
        children, parent = {}, None
        for hit in rows:
            path = _path(hit)
            place = next((i for i, label in enumerate(path[:-1]) if _SIMILAR.fullmatch(section_text(caption(label)))), None)
            if place is not None:
                parent = path[place]
                children.setdefault(path[place + 1], []).append(hit)
        # "BizConnect học được gì từ LinkedIn" is about that system alone.
        chosen = {label: found for label, found in children.items() if named & set(section_text(caption(label)).split())}
        if chosen and not _TAKEN.search(text):
            continue
        # What is left names the product of the document ("BizConnect"): "thanh toán dựa trên nền tảng nào" asks about payment.
        others = named - {word for label in chosen for word in section_text(caption(label)).split()}
        if not children or not others <= _proper_names(rows):
            continue
        children = chosen or children
        lines, quotes = [], []
        for label, found in children.items():
            name = caption(label)
            sentences = [(sentence.strip(), hit) for hit in found for line in hit.content.splitlines()[1:] for sentence in re.split(r'(?<=[.!?])\s+(?=[A-ZĐÀ-Ỹ])', line)
                         if _TAKES.search(sentence) and len(sentence) <= 400]
            # "BizConnect takes inspiration from …" says more than "BNI provides a reference for …".
            sentences.sort(key=lambda item: fold(re.sub(r'^\w+: ', '', item[0])).split()[0] in section_text(name).split())
            sentence, hit = sentences[0] if sentences else ('', found[0])
            lines.append(f"- {name}: {re.sub(r'^(?:Pros|Cons): ', '', sentence)}" if sentence else f'- {name}')
            quotes.append(EvidenceQuote(hit, sentence or label))
        count = f'{len(children)} hệ thống' if len(children) > 1 else 'một hệ thống'
        if chosen:
            sections.append((quotes[0].hit, f'Theo mục “{_label(parent)}”:\n' + '\n'.join(lines), quotes))
            continue
        sections.append((quotes[0].hit, f"Tài liệu nêu {count} được tham khảo, ở mục “{_label(parent)}”: {', '.join(map(caption, children))}.\n" + '\n'.join(lines), quotes))
    return sections or None

