"""Resolve explicit bilingual fields without guessing the language of an entire document."""
from datetime import datetime
import re

from app.features.assistant.assistant_grounding import body
from app.features.assistant.compound_evidence import numeric_dates, retention_statement
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.english_records import proper_name, render_record
from app.features.assistant.policy_evidence import has_private_fields

# Field aliases are also used for matching questions. Distinct codes and dates
# must not compete simply because they share a common prefix.
_ALIASES = {
    'Chụp ảnh': ('chụp ảnh', 'chụp hình'),
    'Công bố': ('công bố',),
    'Cho mượn': ('cho mượn',),
    'Điều phối viên': ('coordinator', 'điều phối viên', 'người điều phối', 'ai điều phối'),
    'Quản lý dự án': ('project manager', 'quản lý dự án', 'trưởng dự án'),
    'Người phụ trách': ('person in charge', 'team lead', 'người phụ trách', 'ai phụ trách'),
    'Địa điểm': ('venue', 'location', 'địa điểm'),
    'Mã tham chiếu': ('reference code', 'reference number', 'mã tham chiếu'),
    'Mã dự án': ('project code', 'project id', 'mã dự án'),
    'Hạn nộp': ('deadline', 'submission deadline', 'hạn nộp', 'hạn chót'),
    'Thời gian lưu giữ': ('retention period', 'thời gian lưu giữ', 'lưu giữ', 'lưu trữ'),
    'Đóng đăng ký': ('đóng đăng ký', 'đăng ký đóng', 'kết thúc đăng ký'),
    'Mở đăng ký': ('mở đăng ký', 'đăng ký mở', 'đăng ký bắt đầu'),
    'Nộp báo cáo': ('nộp báo cáo', 'gửi báo cáo'),
}
_LABELS = {alias: label for label, aliases in _ALIASES.items() for alias in aliases}
_ASK = re.compile(r'\b(?:' + '|'.join(map(re.escape, sorted(_LABELS, key=len, reverse=True))) + r')\b', re.I)
_SKIP = re.compile(
    r'\b(?:tại sao|vì sao|tóm tắt|ngoại lệ|thay đổi|trước đây|nếu|có phải|đúng không|'
    r'điện thoại|email|ngân sách|chi phí|lệ phí|học phí|mật khẩu|tài khoản|địa chỉ|'
    r'chậm trễ|trì hoãn|mở cửa|phòng số|điều khoản|bàn giao|quyền|thay thế|tổng hợp|hết hiệu lực|trừ khi|dự thảo)\b', re.I)


def _field(label, raw):
    value = numeric_dates(raw.strip().removesuffix('.'))
    if label.startswith('Mã '):
        if not re.fullmatch(r'(?=[\w-]*\d)[A-Z0-9][A-Z0-9_-]{1,39}', value):
            return None
    elif label == 'Hạn nộp':
        try:
            datetime.strptime(value, '%d/%m/%Y')
        except ValueError:
            return None
    elif label == 'Thời gian lưu giữ':
        if not re.fullmatch(r'\d+ (?:ngày|tuần|tháng|năm)', value):
            return None
    elif label not in {'Điều phối viên', 'Quản lý dự án', 'Người phụ trách', 'Địa điểm'} or not proper_name(value):
        return None
    return f'{label}: {value}.'


def _records(line, title):
    if ' | ' in line:
        pair = re.fullmatch(r'Cột A: ([^|]+?) \| Cột B: ([^|]+)', line)
        if pair:
            label = _LABELS.get(pair[1].strip().casefold())
            if label and (value := _field(label, pair[2])):
                yield label, value
        return
    # Split only between labelled fields. Keep unrelated continuations attached.
    if ':' in line:
        parts = re.split(r'(?<=\.)\s+(?=[^:.]{1,32}:)', line)
        for part in parts:
            key, _, raw = part.partition(':')
            label = _LABELS.get(key.casefold())
            if label and (value := _field(label, raw)):
                yield label, value
    rule = re.fullmatch(r'The ([a-z]+) (?:must not|may not) (photograph|publish) the ([a-z]+) '
                        r'without (written|prior written) (?:permission|consent)\.', line)
    if rule:
        actor = {'gallery': 'Phòng trưng bày', 'laboratory': 'Phòng thử nghiệm', 'museum': 'Bảo tàng',
                 'team': 'Nhóm', 'company': 'Doanh nghiệp', 'university': 'Trường đại học'}.get(rule[1])
        obj = {'results': 'kết quả', 'photos': 'ảnh', 'sculptures': 'tác phẩm điêu khắc',
               'paintings': 'tranh', 'documents': 'tài liệu', 'records': 'hồ sơ', 'data': 'dữ liệu'}.get(rule[3])
        action = 'Chụp ảnh' if rule[2] == 'photograph' else 'Công bố'
        prior = ' trước' if rule[4] == 'prior written' else ''
        if actor and obj:
            yield action, f'{actor} không được {action.lower()} {obj} nếu chưa được cho phép{prior} bằng văn bản.'
    loan = re.fullmatch(r'The ([a-z]+) lends (?:exactly )?(\d+) ([a-z]+) to (.+?)\.', line)
    if loan and proper_name(loan[4]):
        owner = {'museum': 'Bảo tàng', 'library': 'Thư viện', 'gallery': 'Phòng trưng bày'}.get(loan[1])
        item = {'sculptures': 'tác phẩm điêu khắc', 'paintings': 'bức tranh', 'books': 'cuốn sách',
                'manuscripts': 'bản thảo', 'artifacts': 'hiện vật'}.get(loan[3])
        if owner and item:
            yield 'Cho mượn', f'{owner} cho {loan[4]} mượn {loan[2]} {item}.'
    event = re.fullmatch(r'(.+?) coordinates (?:the )?([a-z]+)\. The venue is (.+?)\.', line)
    if event and proper_name(event[1]) and proper_name(event[3]):
        subject = {'event': 'sự kiện', 'exhibition': 'triển lãm', 'workshop': 'hội thảo',
                   'conference': 'hội nghị', 'festival': 'lễ hội'}.get(event[2])
        if subject:
            yield 'Điều phối viên', f'Điều phối viên {subject}: {event[1]}.'
            yield 'Địa điểm', f'Địa điểm: {event[3]}.'
    text = numeric_dates(line)
    if text.startswith(('Registration ', 'Submit ', 'Send ', 'Deliver ')):
        value = render_record(text, title)
        if value:
            if text.startswith('Registration '):
                yield ('Đóng đăng ký' if value.startswith('Đóng') else 'Mở đăng ký'), value
            elif ' report ' in text:
                yield 'Nộp báo cáo', value
    elif text.startswith(('Keep ', 'Retain ', 'Store ')):
        if value := retention_statement(text):
            yield 'Thời gian lưu giữ', value
    elif ' is led by ' in text:
        if value := render_record(text, title):
            yield 'Người phụ trách', value


def field_lookup(question):
    """An explicit, self-contained field request within the selected documents."""
    explicit = '?' in question or re.search(r'\b(?:cho biết|đối chiếu|xác định|tra cứu)\b', question, re.I)
    return (len(question) <= 350 and bool(explicit) and not _SKIP.search(question)
            and not has_private_fields(question) and bool(_ASK.search(question)))


def bilingual_fields(hits, question, limit):
    if not hits or len(question) > 350 or has_private_fields(question) or _SKIP.search(question):
        return ()
    wanted = list(dict.fromkeys(_LABELS[m[0].casefold()] for m in _ASK.finditer(question)))
    if not wanted:
        return ()
    if 'điều kiện' in question.casefold() and not {'Chụp ảnh', 'Công bố'}.intersection(wanted):
        return ()
    # A citation request changes presentation, not the number of requested fields.
    facts = re.sub(r'\s+(?:và|kèm)\s+(?:trích(?: dẫn)?|ghi|nêu)\s+(?:rõ\s+)?nguồn(?: tương ứng)?[.?!]*$',
                   '', question.strip(), flags=re.I)
    if len(wanted) == 1 and re.search(r'\b(?:và|cùng với|kèm|đồng thời)\b', facts, re.I):
        if wanted[0] != 'Cho mượn' and not (wanted[0] == 'Nộp báo cáo' and 'ngày' in question.casefold()):
            return ()
    docs = {h.document_id for h in hits}
    if len(wanted) * len(docs) > limit:
        return ()
    if len(docs) > 1 and not re.search(r'\b(?:từng|mỗi|cả hai)\b', question, re.I):
        return ()
    found = {}
    for hit in hits:
        for raw in body(hit.content).splitlines():
            line = raw.strip()
            if not 5 <= len(line) <= 400:
                continue
            for label, value in _records(line, getattr(hit, 'title', '') or ''):
                if label not in wanted:
                    continue
                key = (hit.document_id, label)
                if key in found and found[key][1] != value:
                    return ()
                found[key] = (EvidenceQuote(hit, line), value)
    if len(found) != len(wanted) * len(docs):
        return ()
    return tuple(found.values())
