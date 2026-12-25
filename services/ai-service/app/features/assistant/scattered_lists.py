"""Lists a document never writes as a list: its tables, the sources it cites and the roles of the system it describes.

"Nêu tất cả các bảng" has no title to look for, so the general reader answered with a number it made up. The server collects the
places itself, says that the document has no list of its own, and quotes every place.
"""
import re
import unicodedata

from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.document_lists import _ASKING, _BESIDES, _MAX_QUOTES, _WANTS, _tidy
from app.features.assistant.document_sections import section_text
from app.features.assistant.numbered_sections import _path, caption, document_reference, scoped_hits
from app.features.assistant.table_evidence import fold

_SOURCE = re.compile(r'\((?:Sources?|Nguồn|Trích nguồn|Dẫn nguồn)\s*:\s*((?:[^()\n]|\([^()\n]*\))+)\)|^\s*(?:[•*–-]\s*)?(?:Sources?|Nguồn)\s*:\s*(\S.*)$', re.I | re.M)
_HEADS = {'admin': 'quản trị viên', 'administrator': 'quản trị viên', 'secretariat': 'ban thư ký', 'staff': 'nhân viên', 'owner': 'chủ', 'manager': 'quản lý',
          'operator': 'nhân viên vận hành', 'member': 'thành viên', 'user': 'người dùng'}
_PLACES = {'association': 'hiệp hội', 'business': 'doanh nghiệp', 'company': 'công ty', 'platform': 'nền tảng', 'system': 'hệ thống', 'store': 'cửa hàng',
           'shop': 'cửa hàng', 'branch': 'chi nhánh', 'warehouse': 'kho', 'school': 'trường', 'restaurant': 'nhà hàng', 'hotel': 'khách sạn', 'clinic': 'phòng khám'}
_ROLE = re.compile(rf"\b({'|'.join(_PLACES)}) ({'|'.join(_HEADS)})s?\b", re.I)
_VIETNAMESE_ROLE = re.compile(rf"(?<!\w)(quản trị viên|ban thư ký|nhân viên|chủ|quản lý|nhân viên vận hành) ({'|'.join(dict.fromkeys(_PLACES.values()))})(?!\w)", re.I)
_TITLED = re.compile(r'((?:[A-ZĐ][^\W\d_]+ ){1,4})\(([A-Z]{2,4})\)')
_ADMINISTERS = re.compile(r'\b(?:admins?|administrators?|managers?|staff|operators?|quan tri|quan ly|nhan vien|dieu hanh)\b')
_ASKS_ROLES = re.compile(r'\b(?:vai tro|(?:loai|nhom|kieu|doi tuong) nguoi dung|doi tuong su dung|tac nhan|actors?|roles?)\b')


def scattered_sections(hits, question):
    """Sections per document, or None when the question asks for something else."""
    text = document_reference(section_text(question))
    hits, topic = scoped_hits(question, hits, text)
    if not hits or not _WANTS.search(text) or len(text.split()) > 18:
        return None
    left = lambda pattern: set(re.sub(pattern, ' ', topic).split()) - _ASKING - _BESIDES
    typed = unicodedata.normalize('NFC', question).casefold()
    if re.search(r'\bbang\b', topic) and (typed.isascii() or 'bảng' in typed) and not left(r'\bbang(?: bieu)?\b'):
        read = _tables
    elif re.search(r'\bnguon\b|\btham khao\b|\btrich dan\b', text) and not left(r'\b(?:nguon|tham khao|trich dan|dan|su dung|dung)\b'):
        read = _sources
    elif _ASKS_ROLES.search(topic) and not re.search(r'\b(?:nhom|du an|de tai)\b(?! nguoi)', text) and not left(_ASKS_ROLES.pattern + r'|\b(?:tham gia|su dung|dung)\b'):
        read = _roles
    else:
        return None
    documents = {}
    for hit in hits:
        documents.setdefault(hit.document_id, []).append(hit)
    return [section for own in documents.values() if (section := read(own))][:4] or None


def _lines(hits):
    for hit in hits:
        for index, line in enumerate(hit.content.splitlines()):
            if line.strip() and not (index == 0 and re.fullmatch(r'\[.*\]', line.strip())):
                yield hit, line.strip()


def _tables(hits):
    tables, last, above, path = {}, None, '', None
    for hit, line in _lines(hits):
        if _path(hit) != path:
            above, path = '', _path(hit)
        cells = [cell.partition(':')[0].strip() for cell in line.split(' | ')]
        if len(cells) > 1 and all(':' in cell for cell in line.split(' | ')):
            place = above or (_path(hit)[-1:] or ('',))[0]
            # A blank cell or a table cut into two passages does not start another table.
            key = last if last and last[0] == place and (set(cells) <= set(last[1]) or set(last[1]) <= set(cells)) else (place, tuple(cells))
            tables.setdefault(key, []).append(EvidenceQuote(hit, line))
            last = key
        else:
            above, last = above if len(cells) > 1 else line if len(line) <= 90 else '', None
    if not tables:
        return None
    rows = [f"- {f'“{_tidy(caption(place)).rstrip(chr(58))}”: ' if place else ''}{len(quotes)} dòng, gồm các cột: {'; '.join(dict.fromkeys(columns))}"
            for (place, columns), quotes in tables.items()]
    return next(iter(tables.values()))[0].hit, f'Tài liệu có {len(tables)} bảng:\n' + '\n'.join(rows[:_MAX_QUOTES]), [quotes[0] for quotes in tables.values()][:_MAX_QUOTES]


def _sources(hits):
    found = {}
    for hit in hits:
        for match in _SOURCE.finditer(hit.content):
            for one in (match[1] or match[2]).split(';'):
                if one.strip(' .'):
                    found.setdefault(fold(one), (_tidy(one).strip(' .'), EvidenceQuote(hit, match[0].strip())))
    if not found:
        return None
    lines = [f'- {name}' for name, _ in found.values()]
    return next(iter(found.values()))[1].hit, (f'Tài liệu không có mục tài liệu tham khảo riêng, nhưng trong bài có ghi {len(lines)} nguồn:\n'
                                               + '\n'.join(lines[:_MAX_QUOTES])), [quote for _, quote in found.values()][:_MAX_QUOTES]


def _roles(hits):
    """Roles with a short name ("Super Admin (SA)"), then those named after where they work ("association staff")."""
    short, other = {}, {}
    for hit, line in _lines(hits):
        if ' | ' in line:
            continue
        for match in _TITLED.finditer(line):
            if _ADMINISTERS.search(fold(match[1])):
                short.setdefault(match[2], (re.sub(r'(?<=[^\Ws])s$', '', match[1].strip()) + f' ({match[2]})', EvidenceQuote(hit, line)))
        for match in _ROLE.finditer(line):
            head, place = match[2].lower(), match[1].lower()
            other.setdefault(f'{_HEADS[head]} {_PLACES[place]}', (head, f'{_HEADS[head].capitalize()} {_PLACES[place]} ({match[0]})', EvidenceQuote(hit, line)))
        for match in _VIETNAMESE_ROLE.finditer(line):
            other.setdefault(match[0].lower(), (match[1].lower(), match[0][0].upper() + match[0][1:], EvidenceQuote(hit, line)))
    # "Platform administrators" are the Super Admin once that role has its own name.
    named = [*short.values(), *((name, quote) for head, name, quote in other.values()
                                if not short or head not in ('admin', 'administrator', 'secretariat', 'manager', 'quản trị viên', 'ban thư ký', 'quản lý'))]
    if len(short) < 2 and len(named) < 3:
        return None
    hint = f'\n(Bạn hỏi “{next(iter(short))} làm được những gì” để xem việc của một vai trò.)' if short else ''
    return named[0][1].hit, (f'Tài liệu không có mục riêng về vai trò. Trong bài có nêu {len(named)} vai trò:\n'
                             + '\n'.join(f'- {name}' for name, _ in named) + hint), list({quote.quote: quote for _, quote in named}.values())
