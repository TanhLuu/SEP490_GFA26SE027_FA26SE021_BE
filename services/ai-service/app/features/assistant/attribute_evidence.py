"""Unambiguous bilingual lookups over authorized document lines."""
import re

from app.features.assistant.assistant_grounding import body
from app.features.assistant.english_terms import english_prose
from app.features.assistant.policy_evidence import has_private_fields

from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.table_evidence import fold


_LABELS = {
    'du an': 'dự án', 'nhom': 'nhóm', 'san pham': 'sản phẩm', 'don hang': 'đơn hàng',
    'khach hang': 'khách hàng', 'hop dong': 'hợp đồng', 'nhan vien': 'nhân viên',
    'mon hoc': 'môn học', 'lop': 'lớp',
}
_FIELDS = {
    'du an': 'project', 'nhom': '(?:group|team)', 'san pham': 'product',
    'don hang': 'order', 'khach hang': 'customer', 'hop dong': 'contract',
    'nhan vien': 'employee', 'mon hoc': 'course', 'lop': 'class',
}


def _one(hits, pattern, render):
    """Keep an exact span. Conflicting values or distinct sources need normal review."""
    found = {}
    for hit in hits:
        content = body(hit.content)
        for match in pattern.finditer(content):
            start = content.rfind('\n', 0, match.start()) + 1
            end = content.find('\n', match.end())
            line = content[start:end if end >= 0 else None]
            if re.search(r'\b(?:not|unless|except|instead|previously|formerly|never|might|could|no longer)\b', line, re.I):
                return ()
            value = match['value']
            key = (hit.document_id, value)
            if key not in found:
                found[key] = EvidenceQuote(hit, match[0]), render(value)
            if len(found) > 1:
                return ()
    return tuple(found.values())


def _identifiers(hits, query):
    fields = re.split(r' va (?:ma )?', re.sub(r' (?:la gi|la bao nhieu|nao)$', '', query[3:]))
    if len(fields) > 4 or any(field not in _FIELDS for field in fields):
        return ()
    answers = []
    for field in dict.fromkeys(fields):
        label = _FIELDS[field]
        # A group name may be an identifier only when it contains a digit.
        suffix = 'code|id|number' + ('|name' if field == 'nhom' else '')
        pattern = re.compile(
            rf'(?im)^[ \t•*-]*(?:{label} (?:{suffix}))[ \t]*:[ \t]*'
            r'(?P<value>(?=[\w.-]*\d)[\w-]{2,48})[ \t]*(?=$|\|)')
        match = _one(hits, pattern, lambda value: f'Mã {_LABELS[field]}: {value}.')
        if not match:
            return ()
        answers.extend(match)
    return tuple(answers)


def _test_metric(hits, query):
    kinds = {
        'don vi': 'unit', 'tich hop': 'integration', 'he thong': 'system',
        'tai': 'load', 'hieu nang': 'performance', 'chap nhan': 'acceptance',
    }
    tool = re.fullmatch(r'cong cu nao (?:duoc )?(?:dung|su dung) (?:de )?kiem thu (.+)', query)
    if tool and tool[1] in kinds:
        kind = kinds[tool[1]]
        pattern = re.compile(
            rf'(?i)\b{kind} tests? (?:is |are )?(?:run|performed|executed) (?:with|using) '
            r'(?P<value>[a-z][\w-]+)(?= on |[.;]|$)')
        return _one(hits, pattern, lambda name: f'Công cụ {name}.')
    minimum = re.fullmatch(r'(?:moi|tren moi) (kloc|module|service) (?:can )?toi thieu bao nhieu ca kiem thu (.+)', query)
    if minimum and minimum[2] in kinds:
        kind, unit = kinds[minimum[2]], minimum[1]
        pattern = re.compile(
            rf'(?im)^[ \t•*-]*{kind} tests?[^;\n]{{0,240}}?\bat least (?P<value>\d+) test cases per {unit}\b')
        return _one(hits, pattern, lambda n: f'Tối thiểu {n} ca kiểm thử trên mỗi {unit.upper()}.')
    return ()



def exact_attributes(hits, question):
    q = fold(question)
    if 'kiem thu' in q:
        return _test_metric(hits, q)
    if q.startswith('ma '):
        return _identifiers(hits, q)
    version = re.fullmatch(r'phien ban ([a-z][a-z0-9]+)(?: duoc su dung)? (?:la gi|la bao nhieu|nao)', q)
    if version:
        product = re.escape(version[1])
        pattern = re.compile(
            rf'(?im)^[ \t•*-]*{product} (?:version |v)?(?P<value>\d+(?:\.\d+){{0,3}})'
            r'(?=[ \t]*(?:$|\+|\||,))')
        return _one(hits, pattern, lambda v: f'Phiên bản {v}.')
    if re.fullmatch(r'(?:moi |mot )?sprint (?:keo dai |la )?(?:bao nhieu|may) tuan', q):
        return _one(hits, re.compile(r'(?i)\b(?:in|with|uses?) (?P<value>\d+)[ -]weeks? sprints?\b'),
                    lambda v: f'Mỗi sprint kéo dài {v} tuần.')
    if re.fullmatch(r'(?:tong )?(?:cong suc|nguon luc) (?:duoc )?phan bo (?:cho du an )?(?:la )?bao nhieu ngay cong', q):
        return _one(hits, re.compile(r'(?im)^Allocated effort \(man-days\):[ \t]*(?P<value>\d+)(?= \(|$)'),
                    lambda v: f'{v} ngày công.')
    return ()

# Search aliases are hints only. The normal reader and claim verifier still
# decide whether any selected passage actually answers the question.
_ALIASES = {
    'loai tep': r'files?|documents?|\.\w{2,5}',
    'dinh dang': r'formats?|extensions?|\.\w{2,5}',
    'dung luong': r'size|[kmgt]b',
    'so trang': r'pages?',
    'tai lieu': r'documents?',
    'bo sung': r'additional|supplement\w*|more information',
    'ngay': r'days?',
    'tuan': r'weeks?',
    'toi thieu': r'minimum|at least|or later',
    'kiem thu tai': r'load test\w*',
    'kiem thu don vi': r'unit tests?|test cases?',
    'thanh phan': r'components?|covers?|includes?',
    'ap dung': r'appl\w+|covers?',
    'ho tro': r'support\w*|available',
    'chi phi': r'costs?|fees?',
    'doanh thu': r'revenue|sales',
    'ngan sach': r'budget',
    'thoi han': r'deadline|due date',
}


def english_focus(hits, question):
    """Find short passages by concepts and literal anchors, independent of domain."""
    query = fold(question)
    terms = [pattern for key, pattern in _ALIASES.items() if f' {key} ' in f' {query} ']
    anchors = re.findall(r'\b(?:[A-Z]{2,}[0-9]*|[A-Za-z]+-[A-Za-z0-9]+|[A-Z][a-z]+[A-Z][a-zA-Z]*)\b', question)
    if not terms or (not anchors and len(terms) < 2 and 'kiem thu tai' not in query):
        return ()
    patterns = [re.compile(rf'(?<!\w)(?:{term})(?!\w)', re.I) for term in terms]
    required = [re.compile(rf'(?<!\w){re.escape(a)}(?!\w)', re.I) for a in anchors]
    found = {}
    for hit in hits:
        lines = body(hit.content).splitlines()
        for i, line in enumerate(lines):
            if i and lines[i-1].strip() in anchors:
                line = lines[i-1] + '\n' + line
            if (i + 1 < len(lines) and re.match(r'(?i)^(?:unless|except|however|only if|but|instead)\b', lines[i+1])):
                continue
            if not 12 <= len(line) <= 850 or '@' in line or line not in hit.content:
                continue
            if not all(p.search(line) for p in required) or not all(p.search(line) for p in patterns):
                continue
            if not english_prose(line) or has_private_fields(line):
                continue
            found.setdefault((hit.document_id, line), EvidenceQuote(hit, line))
            if len(found) > 4:
                return ()
    return tuple(found.values())


# Only translate a numbered label when the source and question agree on
# both its meaning and ID. Never infer an entity type from the question.
_RECORD_LABELS = {
    "station": "trạm", "warehouse": "kho", "store": "cửa hàng",
    "section": "mục", "chapter": "chương", "article": "điều",
    "machine": "máy", "line": "dây chuyền", "room": "phòng",
    "contract": "hợp đồng", "project": "dự án", "order": "đơn hàng",
}


def record_identifier(question, number):
    """A requested warehouse number must not match a duration or another entity's ID."""
    if number:
        for english, label in _RECORD_LABELS.items():
            if re.search(rf"\b{label} {number}\b", question, re.I):
                return f"{english} {number}"
    return None


def translate_record_label(source, question, text):
    match = re.match(r"([A-Za-z]+) (\d+)\b", source)
    if not match:
        return text
    label = _RECORD_LABELS.get(match[1].lower())
    if not label:
        return text
    target = f"{label} {match[2]}"
    if not re.search(rf"\b{re.escape(target)}\b", question, re.I):
        return text
    return re.sub(rf"^{re.escape(match[0])}\b", target.capitalize(), text, flags=re.I)
