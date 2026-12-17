"""Look up an explicit duration or weight without calculating or converting units."""
import re
from typing import NamedTuple

from app.core.vietnamese_policy import DOCUMENT_CODE
from app.features.assistant.assistant_grounding import body
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.policy_evidence import has_private_fields


_UNIT = re.compile(r'\b(giây|phút|giờ|ngày|tuần|tháng|năm|gam|kg)\b')
_WEIGHT = re.compile(r'\b(?:nặng|khối lượng|trọng lượng)\b')
_FILLER = re.compile(r'\b(?:bao nhiêu|mấy|có|của|là|cần|mất|để|trong|bao lâu|thời gian|thời lượng)\b')
_QUALIFIER = re.compile(
    r'\b(?:không|chưa|nếu|tùy|ngoại trừ|trừ khi|thay đổi|thay thế|điều chỉnh|'
    r'tuy nhiên|riêng|trước đây|dự kiến|except|unless|previously|instead|changed|replaced)\b', re.I)
_MASS = re.compile(r'(?:the )?(?:calibration )?(?:sample|specimen|item|package) '
                   r'(\S+) weighs (\d+) (grams?|kilograms?|kg|g)\.?', re.I)


def _terms(text):
    text = re.sub(r'^mỗi lần\s+', '', text.strip())
    return tuple(_FILLER.sub(' ', _UNIT.sub(' ', text)).strip().rstrip('.').split())


_OBJECT = re.compile(
    r'\b(phiếu|lớp|chuyến|cuộn|cảm biến|máy|thiết bị|mẫu|kiện hàng|sample|specimen|package|device|class)'
    r'(?:\s+mã)?\s+$')
_ALIASES = {'sample': 'mẫu', 'specimen': 'mẫu', 'package': 'kiện hàng',
            'device': 'thiết bị', 'class': 'lớp', 'máy': 'thiết bị'}
_CONTINUATION = re.compile(
    r'^(?:ngoại trừ|trừ|riêng|tuy nhiên|nếu|lưu ý|except|unless|however|if)\b', re.I)


class Measurement(NamedTuple):
    code: str
    unit: str
    terms: tuple[str, ...] | None
    kind: str | None


def _kind(prefix):
    match = _OBJECT.search(prefix.casefold())
    return _ALIASES.get(match[1], match[1]) if match else None


def _without_id(text, code):
    before, _, after = text.casefold().partition(code.casefold())
    prefix = re.sub(r'\bmã\s+$', '', _OBJECT.sub('', before))
    return prefix + ' ' + after


def _request(question):
    codes = DOCUMENT_CODE.findall(question.upper())
    text = question.casefold().strip().rstrip('?.!')
    if (len(codes) != 1 or not re.search(r'\b(?:bao nhiêu|mấy|bao lâu)\b', text)
            or _QUALIFIER.search(text) or re.search(r'\b(?:và|hoặc|tổng|so sánh|chênh lệch)\b', text)):
        return None
    code = codes[0]
    kind = _kind(text.partition(code.casefold())[0])
    text = _without_id(text, code)
    units = _UNIT.findall(text)
    if len(units) > 1 or re.search(r'\d', text):
        return None
    unit = units[0] if units else ''
    if _WEIGHT.search(text):
        if _terms(_WEIGHT.sub(' ', text)) not in ((), ('mẫu',), ('vật',), ('kiện', 'hàng')):
            return None
        return Measurement(code, unit, None, kind)
    if not unit and not re.search(r'\b(?:thời gian|thời lượng|bao lâu)\b', text):
        return None
    return Measurement(code, unit, _terms(text), kind)


def measurement_question(question):
    return _request(question) is not None


def _other_measurement(line, request):
    """Only ignore warnings scoped to a different action and a different unit."""
    code, unit, terms = request.code, request.unit, request.terms
    first, _, tail = line.partition('. ')
    if not unit or not terms or not tail or _QUALIFIER.search(first):
        return False
    if DOCUMENT_CODE.findall(first.upper()) != [code] or DOCUMENT_CODE.search(tail.upper()):
        return False
    if unit in _UNIT.findall(line.casefold()) or not re.search(r'\d+\s+(?:giây|phút|giờ|ngày)\b', first):
        return False
    action = _terms(re.sub(r'\d+', ' ', _without_id(first, code)))
    return bool(action and not set(action).intersection(terms)
                and ' '.join(terms) not in tail.casefold() and ' '.join(action) in tail.casefold())


def _display(sentence, request):
    code, unit, terms = request.code, request.unit, request.terms
    kind = _kind(sentence.casefold().partition(code.casefold())[0])
    if request.kind and kind != request.kind:
        return None
    if terms is None:
        match = _MASS.fullmatch(sentence)
        if not match or match[1].upper() != code:
            return None
        label = 'kg' if match[3].lower().startswith('k') else 'gam'
        if unit and unit != label:
            return None
        return f'{match[1]} nặng {match[2]} {label}.'
    text = _without_id(sentence, code)
    value = re.search(r'(?<![\w.,+-])\d+\s+(giây|phút|giờ|ngày|tuần|tháng|năm)\b', text)
    if not value or len(re.findall(r'\d+', text)) != 1:
        return None
    # Preserve word order, particularly the direction of a route.
    tokens = _terms(re.sub(r'\d+', ' ', text))
    if tokens == terms:
        return sentence
    return None


def conflicting_measurement(hits, question):
    """Do not let a generic code lookup answer for a different named object."""
    request = _request(question)
    if not request or not request.kind:
        return False
    conflict = False
    for hit in hits:
        text = body(hit.content)
        if request.code not in text.upper():
            continue
        for match in DOCUMENT_CODE.finditer(text.upper()):
            if match[0] == request.code:
                if _kind(text[:match.start()]) in (None, request.kind):
                    return False
                conflict = True
    return conflict


def _following_lines(hit, lines, index, hits):
    for line in lines[index+1:]:
        yield hit, line
    position = getattr(hit, 'chunk_index', None)
    if position is None:
        return
    for other in hits:
        if other.document_id == hit.document_id and other.chunk_index == position + 1:
            for line in body(other.content).splitlines():
                yield other, line
            break


def _with_conditions(hit, sentence, display, following):
    """Keep adjacent exceptions with the value and cite each chunk separately."""
    parts = [(hit, sentence)]
    for source, line in following:
        line = line.strip()
        if not line:
            continue
        if not _CONTINUATION.match(line):
            break
        if display != sentence or has_private_fields(line) or '|' in line or DOCUMENT_CODE.search(line.upper()):
            return ()
        if source is parts[-1][0]:
            parts[-1] = (source, parts[-1][1] + '\n' + line)
        else:
            parts.append((source, line))
    if any(len(text) > 700 or text not in source.content for source, text in parts):
        return ()
    return tuple((EvidenceQuote(source, text), display if text == sentence else text) for source, text in parts)


def measurement_passages(hits, question):
    request = _request(question)
    if not request:
        return ()
    code = request.code
    found = {}
    for hit in hits:
        if code not in hit.content.upper():
            continue
        lines = body(hit.content).splitlines()
        for index, line in enumerate(lines):
            if code not in DOCUMENT_CODE.findall(line.upper()):
                continue
            if '|' in line or has_private_fields(line):
                return ()
            if _QUALIFIER.search(line):
                if _other_measurement(line, request):
                    continue
                return ()
            for sentence in re.split(r'(?<=[.!?])\s+', line.strip()):
                if DOCUMENT_CODE.findall(sentence.upper()) != [code] or not 24 <= len(sentence) <= 700:
                    continue
                display = _display(sentence, request)
                if display:
                    if request.terms is not None and request.unit and request.unit not in _UNIT.findall(sentence.casefold()):
                        return ()
                    following = _following_lines(hit, lines, index, hits) if line.strip().endswith(sentence) else ()
                    passages = _with_conditions(hit, sentence, display, following)
                    if not passages:
                        return ()
                    key = (hit.document_id, tuple(quote.quote for quote, _ in passages))
                    found[key] = passages
                    if len(found) > 1:
                        return ()
    return next(iter(found.values()), ())
