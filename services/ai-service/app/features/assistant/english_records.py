"""Lossless rendering of explicit English record fields, never inferred from the question."""
from datetime import datetime
import re

_PART = r"[^\W\d_][^\W\d_]*(?:['’\-][^\W\d_]+)*"
_NAME = rf"{_PART}(?: {_PART}){{1,4}}"


def proper_name(text):
    return bool(re.fullmatch(_NAME, text) and all(
        part[0].isupper() and len(part) > 1 for part in text.split()))


_DATE = r'\d{2}/\d{2}/\d{4}'
_SITES = {
    'office': 'Văn phòng', 'headquarters': 'Trụ sở', 'depot': 'Bến xe',
    'laboratory': 'Phòng thí nghiệm', 'workshop': 'Xưởng',
    'warehouse': 'Kho', 'facility': 'Cơ sở', 'team': 'Nhóm', 'ensemble': 'Đoàn nhạc',
}
_UNITS = {
    'tickets': 'vé', 'passengers': 'hành khách', 'minutes': 'phút', 'hours': 'giờ',
    'sheets': 'tờ', 'pages': 'trang', 'documents': 'tài liệu', 'samples': 'mẫu',
    'items': 'mục', 'people': 'người', 'participants': 'người tham gia',
    'files': 'tệp', 'records': 'bản ghi', 'students': 'học viên', 'seats': 'chỗ',
}
_BASE = {
    'room': 'phòng', 'bus': 'xe buýt', 'box': 'hộp', 'entry': 'mục',
    'session': 'buổi', 'day': 'ngày', 'week': 'tuần', 'month': 'tháng',
    'class': 'lớp', 'file': 'tệp', 'person': 'người', 'group': 'nhóm',
    'container': 'thùng', 'page': 'trang', 'batch': 'đợt',
}


def _annual_limit(text, title):
    header, sep, values = text.partition(' — ')
    match = re.fullmatch(r'(Maximum|Minimum) number of ([a-z]+) per ([a-z]+)', header)
    if not match or not sep or match[3] not in _BASE:
        return None
    unit = _UNITS.get(match[2])
    if match[2] == 'charts' and re.search(r'\b(?:marine|nautical|navigation)\b', title, re.I):
        unit = 'hải đồ'
    if not unit:
        return None
    years = {}
    for cell in values.split('; '):
        pair = re.fullmatch(r'((?:19|20)\d{2}): (\d+) ' + match[2], cell)
        if not pair or pair[1] in years:
            return None
        years[pair[1]] = pair[2]
    if len(years) < 2:
        return None
    bound = 'tối đa' if match[1] == 'Maximum' else 'tối thiểu'
    cells = '; '.join(f'{year}: {value} {unit}' for year, value in years.items())
    return f'Số {unit} {bound} mỗi {_BASE[match[3]]} — {cells}.'


def _valid_date(value):
    try:
        datetime.strptime(value, '%d/%m/%Y')
        return True
    except ValueError:
        return False


def render_record(text, title=''):
    """Only consume entire statements. Qualifiers or unknown units defer to translation."""
    if ' — ' in text:
        return _annual_limit(text, title)
    delivery = re.fullmatch(
        rf'(Send|Submit|Deliver) (?:the )?(final |annual |monthly )?(report|invoice|application) '
        rf'to ({_NAME}) by ({_DATE})(?: (?:using |with )reference ([A-Z]{{2,}}-?\d+))?\.', text)
    if delivery and proper_name(delivery[4]) and _valid_date(delivery[5]):
        verb = {'Send': 'Gửi', 'Submit': 'Nộp', 'Deliver': 'Giao'}[delivery[1]]
        obj = {'report': 'báo cáo', 'invoice': 'hóa đơn', 'application': 'đơn'}[delivery[3]]
        period = {None: '', 'final ': ' cuối cùng', 'annual ': ' năm', 'monthly ': ' tháng'}[delivery[2]]
        code = f' với mã tham chiếu {delivery[6]}' if delivery[6] else ''
        return f'{verb} {obj}{period} cho {delivery[4]} chậm nhất ngày {delivery[5]}{code}.'
    start = re.fullmatch(rf'Registration (starts|opens|ends|closes) at ((?:[01]\d|2[0-3]):[0-5]\d) on ({_DATE})\.', text)
    if start and _valid_date(start[3]):
        action = 'Mở' if start[1] in ('starts', 'opens') else 'Đóng'
        return f'{action} đăng ký lúc {start[2]} ngày {start[3]}.'
    alert = re.fullmatch(r'The (original contact|manager|supervisor|coordinator) must be (?:informed|notified) '
                         r'within (\d+) (minutes?|hours?|days?) if a (delay|failure|disruption) occurs\.', text)
    if alert:
        role = {'original contact': 'đầu mối liên hệ ban đầu', 'manager': 'người quản lý',
                'supervisor': 'người giám sát', 'coordinator': 'điều phối viên'}[alert[1]]
        event = {'delay': 'chậm trễ', 'failure': 'sự cố', 'disruption': 'gián đoạn'}[alert[4]]
        unit = {'minute': 'phút', 'hour': 'giờ', 'day': 'ngày'}[alert[3].rstrip('s')]
        return f'Khi có {event}, phải thông báo cho {role} trong vòng {alert[2]} {unit}.'
    lead = re.fullmatch(rf'The ([a-z]+(?: [a-z]+){{0,5}}) is led by ({_NAME})\.'
                        rf'(?: The ([a-z]+) is located at ({_NAME})\.)?', text)
    if not lead or not proper_name(lead[2]):
        return None
    # The document title identifies the subject. Never substitute the venue for the activity.
    if re.match(re.escape(lead[1]) + r'\b', title, re.I):
        subject = title[:len(lead[1])]
    else:
        subject = {'restoration team': 'nhóm phục chế', 'research team': 'nhóm nghiên cứu',
                   'project': 'dự án', 'team': 'nhóm', 'committee': 'ủy ban'}.get(lead[1])
        if not subject:
            return None
    result = f'Người phụ trách {subject} là {lead[2]}.'
    if not lead[3]:
        return result
    site = _SITES.get(lead[3])
    if lead[3] == 'studio' and 'film' in lead[1]:
        site = 'Xưởng phim'
    if not site or not proper_name(lead[4]) or (lead[3] == 'depot' and 'bus' not in lead[1].split()):
        return None
    return f'{result} {site} đặt tại {lead[4]}.'
