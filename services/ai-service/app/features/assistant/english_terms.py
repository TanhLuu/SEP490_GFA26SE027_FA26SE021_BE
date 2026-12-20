"""Render unambiguous terms in reviewed English evidence, retaining the original citation."""
import re

from app.features.assistant.assistant_grounding import body


# Translate components, never associate a document, question or object with an answer.
_ROLES = {
    'manager': 'người quản lý', 'supervisor': 'người giám sát',
    'director': 'giám đốc', 'coordinator': 'điều phối viên',
    'clerk': 'nhân viên', 'officer': 'cán bộ', 'inspector': 'thanh tra viên',
    'engineer': 'kỹ sư', 'technician': 'kỹ thuật viên', 'astronomer': 'nhà thiên văn học',
    'researcher': 'nhà nghiên cứu', 'curator': 'người phụ trách bộ sưu tập',
    'librarian': 'thủ thư', 'editor': 'biên tập viên', 'accountant': 'kế toán viên',
    'physician': 'bác sĩ', 'nurse': 'điều dưỡng', 'operator': 'nhân viên vận hành',
}
_QUALIFIERS = {
    'warehouse': 'kho', 'inventory': 'hàng tồn kho', 'museum': 'bảo tàng',
    'library': 'thư viện', 'laboratory': 'phòng thí nghiệm', 'workshop': 'xưởng',
    'factory': 'nhà máy', 'office': 'văn phòng', 'project': 'dự án',
    'production': 'sản xuất', 'sales': 'kinh doanh', 'finance': 'tài chính',
    'safety': 'an toàn', 'maintenance': 'bảo trì', 'quality control': 'kiểm soát chất lượng',
    'technical': 'kỹ thuật', 'duty': 'đang trực', 'lead': 'trưởng', 'chief': 'trưởng',
}
_ELEMENTS = {
    'iron': 'sắt', 'copper': 'đồng', 'silver': 'bạc', 'zinc': 'kẽm', 'calcium': 'canxi',
    'cobalt': 'coban', 'nickel': 'niken', 'aluminium': 'nhôm',
    'aluminum': 'nhôm', 'sodium': 'natri', 'potassium': 'kali', 'magnesium': 'magiê',
}
_COMPOUNDS = {'oxide': 'oxit', 'chloride': 'clorua', 'sulfate': 'sunfat', 'carbonate': 'cacbonat'}
_BOUNDS = {'less than': 'dưới', 'below': 'dưới', 'under': 'dưới', 'more than': 'hơn',
           'above': 'trên', 'over': 'trên', 'at least': 'ít nhất', 'at most': 'tối đa',
           'no more than': 'không quá', 'up to': 'tối đa', 'exactly': 'đúng'}
_UNITS = {'second': 'giây', 'minute': 'phút', 'hour': 'giờ', 'day': 'ngày', 'week': 'tuần',
          'month': 'tháng', 'year': 'năm', 'working day': 'ngày làm việc', 'business day': 'ngày làm việc',
          'degree celsius': 'độ C', 'degree fahrenheit': 'độ F', 'kilogram': 'kg', 'meter': 'mét',
          'kilometer': 'km', 'centimeter': 'cm', 'millimeter': 'mm', 'euro': 'euro'}
_MEASURE = re.compile(
    r'(?P<subject>[a-z ]+?) (?:lasts?|takes?|costs?|weighs?|measures?|is|are|must remain|must be) '
    r'(?:(?P<bound>' + '|'.join(_BOUNDS) + r') )?(?P<number>\d{1,8}) (?P<unit>[a-z ]+)\.')
_ACTIONS = {
    'sign': 'ký', 'approve': 'duyệt|phê chuẩn', 'authorize': 'cho phép|cấp phép|phê duyệt',
    'inspect': 'kiểm tra|kiểm định', 'review': 'xem xét|rà soát', 'check': 'kiểm tra',
    'manage': 'quản lý', 'issue': 'phát hành|cấp', 'receive': 'nhận', 'prepare': 'chuẩn bị',
    'process': 'xử lý',
}
_RESTRICTED = re.compile(
    r'\b(?:not|never|no|unless|except|if|when|before|after|may|might|or|and|but|without|instead|'
    r'on|at|from|within|for|in|only|also|either|under|outside|every|each|as long as|'
    r'previously|formerly|until|during|sometimes|usually|must|should|could|whether|neither|nor|'
    r'provided|subject to|depending|excepted|while|once|instead of|prior to|according to)\b', re.I)


def english_prose(text):
    # Word processors insert curly punctuation and non-breaking spaces in English text.
    text = re.sub(r'[–—‘’“”…  ]', ' ', text)
    return (not re.search(r'[^\x00-\x7f]', text)
            and len(re.findall(r'\b(?:the|a|an|for|in|of|is|are|to|can|only|by|with|on|at|from|must|shall|within|during|before|after|should|be)\b',
                               text, re.I)) >= 2)


def _role(phrase, title):
    qualifier, _, name = phrase.rpartition(' ')
    if name not in _ROLES:
        return None
    if not qualifier:
        return _ROLES[name]
    if qualifier == 'station' and re.search(r'\b(train|railway|railroad|metro)\b', title, re.I):
        return 'trưởng ga' if name == 'manager' else _ROLES[name] + ' nhà ga'
    if qualifier in _QUALIFIERS:
        return _ROLES[name] + ' ' + _QUALIFIERS[qualifier]
    return None


def reviewed_term(question, proof):
    """Only a whole, single, affirmative clause with one answer slot is eligible."""
    if len(proof) != 1:
        return None
    quote = proof[0]
    sentence = body(quote.quote).casefold()
    title = (getattr(quote.hit, 'title', '') or '').strip()
    heading, newline, rest = sentence.partition('\n')
    if newline and heading.strip() == title.casefold():
        sentence = rest.strip()
    question = question.casefold().strip()
    if (not re.fullmatch(r'[a-z0-9 ]{23,200}\.', sentence)
            or re.search(r'\b(?:tên|và|hay|hoặc|không|trừ|nếu|khi nào|ở đâu|vì sao|'
                         r'tại sao|giải thích|so sánh|những ai|điều kiện|liệt kê|tất cả|thời gian)\b|\d|[;:]', question)
            or '?' in question.rstrip('?')
            or sentence not in [s.strip().casefold() for s in re.split(
                r'(?<=[.!?])\s+|\n+', body(getattr(quote.hit, 'content', '') or ''))]):
        return None
    if re.search(r'\b(?:bao nhiêu|bao lâu|mấy)\b', question):
        number = re.fullmatch(r'(?:the )?([a-z ]+) is (\d{1,8})\.', sentence)
        if (number and not _RESTRICTED.search(number[1])
                and re.search(r'\bsố (?:mấy|bao nhiêu)\b', question)):
            return 'số ' + number[2]
        advance = re.search(r'\b(at least|at most|exactly) (\d{1,6}) (hours?|days?|weeks?) in advance\.$', sentence)
        if (advance and 'trước bao lâu' in question and len(re.findall(r'\d+', sentence)) == 1
                and not re.search(r'\b(?:no|not|never|unless|except|or|and)\b', sentence)):
            return f'trước {_BOUNDS[advance[1]]} {advance[2]} {_UNITS[advance[3].removesuffix("s")]}'
        measure = _MEASURE.fullmatch(sentence)
        if not measure or _RESTRICTED.search(measure['subject']):
            return None
        label = measure['unit'].replace('degrees ', 'degree ')
        unit = _UNITS.get(label) or _UNITS.get(label.removesuffix('s'))
        if not unit:
            return None
        return ' '.join(filter(None, (_BOUNDS.get(measure['bound']), measure['number'], unit)))
    if re.search(r'\d', sentence) or _RESTRICTED.search(sentence.removeprefix('only the ')):
        return None
    if re.search(r'\bai\b', question):
        recipient = re.fullmatch(
            r'(?:[a-z]+ ){1,6}(?:are|is) (?:sent|delivered|handed|forwarded|assigned|given) to the '
            r'([a-z ]+?)(?: immediately)?\.', sentence)
        actor = re.fullmatch(
            r'(only )?the ([a-z ]+?) (?:can )?(' + '|'.join(_ACTIONS) + r')(?:s|es)? [a-z ]+\.', sentence)
        if recipient and re.search(r'\b(?:cho ai|tới ai|đến ai|ai nhận|ai tiếp nhận)\b', question):
            return _role(recipient[1], title)
        if actor and question.startswith('ai ') and re.search(r'\b(?:' + _ACTIONS[actor[3]] + r')\b', question):
            role = _role(actor[2], title)
            if role:
                return ('Chỉ ' if actor[1] else '') + role
    if re.search(r'\b(?:chứa|gồm) (?:hợp )?chất (?:gì|nào)\b', question):
        compound = re.fullmatch(r'(?:[a-z]+ ){1,6}contains? ([a-z]+) ([a-z]+)\.', sentence)
        if compound and compound[1] in _ELEMENTS and compound[2] in _COMPOUNDS:
            return _COMPOUNDS[compound[2]] + ' ' + _ELEMENTS[compound[1]]
    return None
