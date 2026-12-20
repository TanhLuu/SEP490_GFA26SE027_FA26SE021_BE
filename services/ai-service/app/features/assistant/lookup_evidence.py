"""Rank source lines for focused questions without sending entire books to the model."""
from collections import Counter, defaultdict
from dataclasses import dataclass
from math import log
import re

from app.core.vietnamese_policy import DOCUMENT_CODE, is_vietnamese_prose
from app.features.knowledge.schemas import ContextHit

from app.features.assistant.assistant_grounding import body, words
from app.features.assistant.assistant_evidence import independent_question
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.measurement_evidence import measurement_question
from app.features.assistant.document_sections import leading_section
from app.features.assistant.policy_evidence import dated_payment_request, has_private_fields

_STOP = set(words('theo tài liệu trong bảng cho tôi hỏi là gì nào ai và của ở có được bao nhiêu '
                  'cho biết thì tại từ ngày vào số hãy về với những này đó một để'))
_COMPLEX = re.compile(r'\b(?:so sanh|liet ke|tat ca|toan bo|tong hop|giai thich|tai sao|vi sao|'
                      r'ngoai tru|truong hop|khong|thay doi|chenh lech|tinh tong)\b')


_DOCUMENT = r'(?:tai lieu|van ban|bao cao|quy che|giao trinh|so tay)(?: nay)?'
_MENTION = r'(?:(?:co )?(?:nhac den|de cap(?: den)?|neu|liet ke|ghi nhan)|co)'
_ITEMS = r'(?:ten )?(?:(?:nhung|cac) )?(.+?)'
_INVENTORY = (
    re.compile(rf'(?:trong )?{_DOCUMENT} {_MENTION} {_ITEMS} nao'),
    re.compile(rf'(?:hay |vui long )?liet ke {_ITEMS} (?:duoc {_MENTION} )?trong {_DOCUMENT}'),
    re.compile(rf'(?:cac|nhung) (.+?) (?:nao )?(?:duoc )?{_MENTION} trong {_DOCUMENT}(?: la gi)?'),
)


def inventory_subject(question):
    """Strip the entire request, keeping qualifiers such as 'bắt buộc'."""
    query = ' '.join(words(question))
    for pattern in _INVENTORY:
        match = pattern.fullmatch(query)
        if match and not re.search(r'\b(?:va|hoac|voi|cung|khac nhau|khong|ngoai tru|so sanh|nao)\b', match[1]):
            return match[1]
    return None


def missing_inventory_topic(hits, question):
    """Reject a shared generic noun alone, only on complete Vietnamese sources."""
    topic = inventory_subject(question)
    if not topic:
        return False
    head, *rest = topic.split()
    qualifiers = set(rest) - _STOP
    if not qualifiers or not hits:
        return False
    shared = False
    for hit in hits:
        tokens = set(words(hit.content))
        if tokens & qualifiers or not is_vietnamese_prose(body(hit.content)):
            return False
        shared |= head in tokens
    return shared


_QUALIFIED_LIST = re.compile(
    r'\b(?:neu|ngoai tru|tru khi|tuy nhien|thay the|khong con|dinh chinh|chi ap dung|'
    r'truoc day|vi du|chang han|ngoai le|bo qua|chi thi|thay doi|huy bo|ngoai ra|bo sung)\b')


def _named_list(sentence, clause, head, topic, context, under_heading):
    tokens = re.findall(r'[^\W_]+', sentence)
    named = {i for i, token in enumerate(tokens) if i and token[0].isupper()}
    if len(named) < 2 or ' va ' not in clause:
        return False
    if under_heading and re.search(r'\b(?:su dung|thuc hanh voi|bao gom|gom)\b', clause):
        return True
    return (clause.startswith(head + ' ') and 1 in named
            and any(i >= 3 and words(' '.join(tokens[i-2:i])) == ('va', head) for i in named)
            and (clause.startswith(topic + ' ') or context.startswith(clause + ' ' + topic + ' ')))


def inventory_passages(hits, question, limit):
    """Extract explicit declarations without using a heading as a factual answer."""
    topic = inventory_subject(question)
    if not topic or len(topic.split()) < 2:
        return ()
    subject = re.compile(rf'\b{re.escape(topic)}\b')
    declaration = re.compile(rf'^(?:(?:cac|nhung) )?{re.escape(topic)} (?:bao gom|gom|la) .+')
    head = topic.split()[0]
    result = {}
    for hit in hits:
        content = body(hit.content)
        header = hit.content.partition('\n')[0]
        under_heading = (header.startswith('[') and header.endswith(']') and '›' in header
                         and ' '.join(words(header[:-1].rsplit('›', 1)[1])) == topic)
        for line in content.splitlines():
            context = ' '.join(words(line))
            if not under_heading and (not subject.search(context) or line.startswith('[')):
                continue
            if '|' in line or has_private_fields(line) or _QUALIFIED_LIST.search(context):
                return ()
            found = False
            for sentence in re.split(r'(?<=[.!?])\s+', line.strip()):
                clause = ' '.join(words(sentence))
                if not (declaration.match(clause) or _named_list(sentence, clause, head, topic, context, under_heading)):
                    continue
                if (not 24 <= len(sentence) <= 700 or sentence not in hit.content
                        or not is_vietnamese_prose(sentence) or sentence.endswith(('?', ':'))
                        or re.search(r'\b(?:khong|cam|nhung chi|tru|goi y)\b', clause)):
                    return ()
                found = True
                result[hit.document_id, sentence] = (EvidenceQuote(hit, sentence), sentence)
                if len(result) > limit:
                    return ()
            # Leave mixed lists, continuations and exceptions to the full reading workflow.
            if not found:
                return ()
    return tuple(result.values())


_RECORD = r"(?:phiếu|mẫu|đơn hàng|hồ sơ|biên bản|hợp đồng|sản phẩm|thiết bị|lô hàng|dự án)"
_KEY = r"([a-z]{2,8}[-_]?\d{3,12})"
_RECORD_QUERY = re.compile(
    rf"(?:{_RECORD} (?:mã )?|mã (?:{_RECORD} )?){_KEY} "
    r"[^?!.]*(?:bao nhiêu|ngày nào|lúc nào|ở đâu|là gì|khi nào|mấy giờ|bao lâu)[^?!.]*[?.]?")
_RECORD_SUFFIX = re.compile(
    rf"(?:thời gian|thời hạn|ngày giao|ngày hết hạn|trạng thái|giá|khối lượng|số lượng|địa điểm)"
    rf" (?:của )?{_RECORD} (?:mã )?{_KEY} (?:là )?(?:bao nhiêu|ngày nào|ở đâu|khi nào|gì|bao lâu)[?.]?")


def record_key(question):
    text = " ".join(question.casefold().split())
    match = _RECORD_QUERY.fullmatch(text) or _RECORD_SUFFIX.fullmatch(text)
    if not match or len(DOCUMENT_CODE.findall(question.upper())) != 1:
        return None
    normalized = " ".join(words(question))
    if _COMPLEX.search(normalized) or re.search(r"\b(?:va|hoac|hay|neu|khac|thay cho)\b", normalized):
        return None
    return match[1]


def missing_record_code(hits, question):
    """Only rule out a single explicit record key, never a topic or a comparison."""
    code = record_key(question)
    if not code:
        return False
    # Codes may be split by Word formatting or stored in the source title.
    key = re.sub(r"[-_]", "", code)
    # A source may express a range or abbreviate a series (AB100–199).
    prefix = re.match(r"[a-z]+", key)[0]
    if any(re.search(rf"\b{prefix}[-_ ]?\d+\s*(?:[-–—,/]|đến|tới|to)\s*(?:{prefix})?[-_ ]?\d", hit.content, re.I)
           for hit in hits):
        return False

    def compact(value):
        return re.sub(r"[\W_]", "", value.casefold())
    return not any(key in compact(hit.content) for hit in hits) and not any(
        key in compact(hit.title or "") for hit in hits)


def asks_funder(question):
    """Only single-role questions. Compound questions still need the full review."""
    text = ' '.join(words(question))
    return bool(re.fullmatch(
        r"ai (?:la (?:nguoi|don vi|to chuc|nha) )?(?:tai tro|cap kinh phi|dai tho)(?: .+)?", text)
        and not re.search(r"\b(?:va|hay|hoac|neu|khong|tru|nhung)\b", text))


# A price, an organizer or a contact alone does not identify who provided funds.
_FUNDING = re.compile(
    r"\b(?:tai tro|bao tro|kinh phi|tai chinh|ho tro|dong gop|dong hanh|ngan sach|"
    r"chi tra|thanh toan|dai tho|cap phat|trang trai|chi phi|chiu phi|nguon tien|"
    r"bo tien|cap tien|von|nguon luc|vien tro|cho tang|quyen gop|ben chi|dau tu|"
    r"sponsor\w*|fund\w*|grant\w*|donor\w*|financ\w*|backed|paid|support\w*|budget\w*|"
    r"underwr\w*|contribut\w*|donat\w*|costs?|expenses?)\b")


def funding_hint(text):
    return bool(re.search(r"\bquỹ\b", text, re.I) or _FUNDING.search(' '.join(words(text))))


_CLOCK = re.compile(
    r"\d\s*(?::|h|giờ|am|pm)|\b(?:giờ|sáng|trưa|chiều|tối|đêm|lúc|rưỡi|canh|khuya|"
    r"noon|midnight|morning|afternoon|evening|o.clock|hours?|scheduled|tbd|dự kiến|chưa chốt|chưa xác định|không cố định|bắt đầu|kết thúc|mở cửa|đóng cửa|khai mạc|\d{1,2}[.]\d{2}|[0-2]\d[0-5]\d)\b", re.I)
_PRICE = re.compile(
    r"[$€£¥₫]|\b(?:vé|phí|giá|tiền|đồng|triệu|nghìn|ngàn|miễn|thu|trả|vào cửa|"
    r"vnd|vnđ|usd|eur|ticket\w*|admission|price\w*|cost\w*|free|fee\w*|charge\w*|complimentary)\b", re.I)


def missing_requested_field(hits, question):
    """Check field signals across every selected document, never just the top hits."""
    if asks_funder(question):
        hint = funding_hint
    else:
        text = " ".join(question.casefold().split())
        if re.search(r"\b(?:và|hoặc|nếu|hay|so sánh)\b", text):
            return False
        if re.fullmatch(r"[\w -]+ (?:bắt đầu|kết thúc|mở cửa|đóng cửa) lúc mấy giờ[?.]?", text):
            hint = _CLOCK.search
        elif re.fullmatch(r"giá vé [\w -]+ bao nhiêu[?.]?", text):
            hint = _PRICE.search
        else:
            return False
    return not any(hint(hit.title or '') or hint(hit.content) for hit in hits)


def direct_fact_question(question):
    """A single named fact, not a request for an explanation or several values."""
    text = ' '.join(words(question))
    if (_COMPLEX.search(text) or question.count('?') > 1 or text.count('bao nhieu') > 1
            or re.search(r'\b(?:va|hoac|neu|hay|tom tat|dich|phan tich|tinh|khac nhau|ngoai le|the nao|'
                         r'nhu tren|truoc do|nay|kia|ay|con|vay|vi du|bao gom)\b', text)):
        return False
    # A bare amount can depend on an earlier tier, period or unit. Require a
    # counted object after "bao nhiêu" before taking the verbatim route.
    return bool(re.fullmatch(r'(?:\w+ ){3,24}(?:la gi|bao nhieu(?: \w+){1,12})', text)) and independent_question(question)


def standalone_lookup(question):
    """An explicit first-turn factual question needs retrieval, not a model rewrite."""
    text = ' '.join(words(question))
    if re.search(r'\b(?:tom tat|so sanh|liet ke|dich|giai thich|phan tich|tong hop|tai sao|vi sao|'
                 r'khac nhau|chenh lech|hay khong|va|hoac)\b', text):
        return False
    return bool(re.fullmatch(
        r'.+ (?:co phai .+ khong|(?:xu ly|lam) (?:ra sao|the nao|gi)|'
        r'(?:la |tinh theo )?(?:bao nhieu|muc nao|ngay nao|may gio))', text))


def selected_fact_question(question):
    """First turn, one selected document, explicit subject and factual intent."""
    text = ' '.join(words(question))
    # A request for the reason behind an explicit yes/no condition does not
    # change the search scope. Only normalize for routing; retrieval and
    # verification still receive the complete question, including the reason.
    if re.search(r'\bco (?:duoc|can|phai) .+ khong va (?:vi|tai) sao$', text):
        text = text.rsplit(' va ', 1)[0]
    # A final yes/no particle is not a negated instruction. Two explicit
    # conditions in one turn can also end in the follow-up idiom "thì sao".
    paired = bool(re.fullmatch(r'neu (?:\w+ ){4,22}con neu (?:\w+ ){2,10}thi sao', text))
    if (not 6 <= len(text.split()) <= 36 or _COMPLEX.search(text.removesuffix(' khong'))
            or re.search(r'\b(?:tom tat|phan tich|dich|viet lai|so sanh|tinh toan|chenh lech|'
                         r'tai sao|vi sao|giai thich|nhu tren|truoc do|do la|nay|kia|vay)\b', text)):
        return False
    if (text.startswith(('thoi gian ', 'thoi han ')) and ' va ' in text
            and text.endswith(' khac nhau nhu the nao') and independent_question(question)):
        return True
    if paired:
        from app.features.assistant.assistant_evidence import needs_previous_context
        return not needs_previous_context(question, same_subject_only=True)
    return bool(re.search(r'\b(?:bao nhieu|bao lau|may (?:gio|ngay|thang|nam)|'
                          r'co (?:duoc|can|phai) .+ khong|ai (?:duoc|co quyen)|theo .{1,35} nao|bang .{1,35} nao)\b', text)
                and independent_question(question))


def field_question(question):
    """Standalone lookups in an explicit selection do not need a model rewrite."""
    if (record_key(question) or dated_payment_request(question) or measurement_question(question)
            or re.fullmatch(r"địa điểm [\w -]+ ở đâu[?.]?", question, re.I)):
        return True
    text = ' '.join(words(question))
    if _COMPLEX.search(text) or re.search(r'\b(?:tom tat|dich|viet lai|thu nhat|thu hai)\b', text):
        return False
    return bool(re.search(r'\b(?:ma .+ la gi|ai (?:la nguoi|lam|truc|phu trach|tiep nhan|cap kinh phi|tai tro) .+|'
                          r'.+ (?:gia|tong so|hoi vien) (?:la )?bao nhieu|'
                          r'thang \d+ nam \d{4} .+ bao nhieu .+)\b', text)
                or (DOCUMENT_CODE.search(question) and 'bao nhieu' in text))


@dataclass(frozen=True)
class Line:
    hit: ContextHit
    text: str
    index: int
    tokens: tuple

    def excerpt(self):
        """Keep adjacent context, including exceptions and flattened table headings."""
        lines = body(self.hit.content).splitlines()
        if ' | ' in self.text:
            return EvidenceQuote(self.hit, self.text)
        left = right = self.index
        for other in (self.index + 1, self.index - 1):
            if not 0 <= other < len(lines):
                continue
            a, b = min(left, other), max(right, other)
            excerpt = '\n'.join(lines[a:b + 1])
            if len(excerpt) <= 700 and not has_private_fields(excerpt):
                left, right = a, b
        return EvidenceQuote(self.hit, '\n'.join(lines[left:right + 1]).strip())


def _lines(hits):
    seen = set()
    for hit in hits:
        header = hit.content.partition('\n')[0] if hit.content.startswith('[') else ''
        lines = body(hit.content).splitlines()
        for i, line in enumerate(lines):
            key = hit.document_id, header, line
            if key in seen or not line.strip() or len(line) > 700 or has_private_fields(line):
                continue
            seen.add(key)
            yield Line(hit, line, i, words(line))


def _pairs(tokens):
    return {p for p in zip(tokens, tokens[1:]) if not set(p) <= _STOP}


def _rank(lines, tokens):
    wanted = set(tokens) - _STOP
    pairs = _pairs(tokens)
    seen = Counter(t for line in lines for t in set(line.tokens) & wanted)
    weights = {t: 1 + log((len(lines) + 1) / (seen[t] + 1)) for t in wanted}
    ranked = []
    for line in lines:
        overlap = set(line.tokens) & wanted
        if len(overlap) < 2:
            continue
        matches = _pairs(line.tokens) & pairs
        score = sum(weights[t] for t in sorted(overlap)) + 3 * len(matches)
        ranked.append((score, line))
    # Prefer the requested ID over boilerplate without losing neighbouring evidence.
    codes = {t for t in tokens if DOCUMENT_CODE.fullmatch(t.upper())}
    if len(codes) == 1:
        ranked = [(score, line) if codes.intersection(line.tokens) else (score * .35, line)
                  for score, line in ranked]
    # Stable order retains the original vector ranking for tied passages.
    return sorted(ranked, key=lambda item: -item[0])


def ranked_paragraphs(quotes, question):
    """Narrow an ambiguous review to strongly matching original paragraphs, never model text."""
    tokens = words(question)
    pairs = _pairs(tokens)
    lines = []
    for source, q in enumerate(quotes):
        text = body(q.quote)
        if has_private_fields(text):
            continue
        rows = text.splitlines()
        for row in rows:
            if '|' not in row and 24 <= len(row) <= 700 and row in q.hit.content:
                lines.append(Line(q.hit, row, source, words(row)))
    ranked = _rank(lines, tokens)
    if not ranked:
        return ()
    best = ranked[0][0]
    selected = []
    for score, line in ranked:
        if score < best * .55:
            break
        if len((set(line.tokens) & set(tokens)) - _STOP) < 3 or not (_pairs(line.tokens) & pairs):
            continue
        # Never detach an exception from its rule or use text outside the reviewed quote.
        original = quotes[line.index]
        rows = body(original.quote).splitlines()
        i = rows.index(line.text)
        condition = r'^(?:ngoai le|ngoai tru|tru khi|tuy nhien|neu|chi ap dung|except|unless)\b'
        start = i - 1 if i and re.match(condition, ' '.join(line.tokens)) else i
        end = i + 1
        while end < len(rows) and re.match(condition, ' '.join(words(rows[end]))):
            end += 1
        text = '\n'.join(rows[start:end])
        if len(text) > 700 or text not in original.quote:
            return ()
        candidate = EvidenceQuote(line.hit, text)
        if candidate not in selected:
            selected.append(candidate)
            if len(selected) > 3:
                return ()
    # Review messages already strip metadata. A change of order or header alone
    # must never trigger another verdict on the very same evidence.
    if {q.quote for q in selected} == {body(q.quote) for q in quotes}:
        return ()
    return tuple(selected)


def _code_field(text, tokens, wanted):
    codes = DOCUMENT_CODE.findall(text)
    if not codes:
        return False
    if 'ma' in wanted:
        return True
    return (len(codes) == 1 and set(words(codes[0])) <= wanted
            and 'bao nhieu' in ' '.join(tokens)
            and bool(re.search(r'\d', DOCUMENT_CODE.sub('', text))))


def _literal(line, tokens):
    """Only use an unambiguous field lookup verbatim. Never compute or interpolate."""
    if not 24 <= len(line.text) <= 700 or _COMPLEX.search(' '.join(tokens)):
        return None
    wanted = set(tokens) - _STOP
    present = set(line.tokens)
    quote = line.text
    if ' | ' in line.text:
        first = line.text.partition(' | ')[0].partition(': ')[2]
        keys = words(first)
        if not keys or f" {' '.join(keys)} " not in f" {' '.join(tokens)} ":
            return None
        # A section title may qualify a row, but is not itself evidence of a value.
        header = line.hit.content.partition('\n')[0] if line.hit.content.startswith('[') else ''
        if '[cột ' in line.text and line.index:
            previous = body(line.hit.content).splitlines()[line.index - 1]
            if '[cột ' in previous and all(
                part.partition(': ')[0] == label.partition(': ')[0]
                for part, label in zip(previous.split(' | '), line.text.split(' | '))
            ) and not re.search(r': [^|]*\d', previous):
                quote = previous + '\n' + line.text
                present.update(words(previous))
        if wanted - present - set(words(header)) or not (wanted & present - set(keys)):
            return None
        if not re.search(r'\d', line.text) or '[trống]' in first:
            return None
    elif not (wanted <= present and len(wanted) >= 3 and (
            _code_field(line.text, tokens, wanted)
            or ('ai' in tokens and len(wanted) >= 5 and 'phu trach' in ' '.join(line.tokens)))):
        return None
    if (len(quote) > 700 or quote not in line.hit.content or has_private_fields(quote)
            or re.search(r'\b(?:email|dien thoai|dia chi|mat khau)\b', ' '.join(words(quote))) or '@' in quote):
        return None
    return EvidenceQuote(line.hit, quote)


def _period_price(hits, question):
    """Legacy Word flattens each price table into a header and whitespace-separated rows."""
    request = re.fullmatch(
        r'(?:theo (?:bang|bieu) (?:gia|phi)(?: dau nam)? )?goi (.+?) (?:ky )?(\d+) thang '
        r'(?:co )?(?:gia|phi)(?: la)? bao nhieu', ' '.join(words(question)))
    if not request:
        return None
    matches = []
    for hit in hits:
        lines = body(hit.content).splitlines()
        for i, header in enumerate(lines):
            normalized = ' '.join(words(header))
            if not re.fullmatch(r'goi(?: ky \d+ thang){2,}', normalized):
                continue
            periods = re.findall(r'ky (\d+) thang', normalized)
            if periods.count(request[2]) != 1:
                continue
            for end, row in enumerate(lines[i + 1:], i + 1):
                name, *amounts = row.replace(' | ', ' ').rsplit(maxsplit=len(periods)) or ['']
                if len(amounts) != len(periods) or not all(re.fullmatch(r'\d+(?:[.,]\d{3})*', a) for a in amounts):
                    break
                if ' '.join(words(name)) == request[1]:
                    text = '\n'.join(lines[i:end + 1])
                    if len(text) <= 700 and text in hit.content and not has_private_fields(text):
                        value = amounts[periods.index(request[2])]
                        matches.append((EvidenceQuote(hit, text), f'Gói {name}, kỳ {request[2]} tháng: {value}.'))
    return matches[0] if len(matches) == 1 else None


def _clause_matches(ranked, query, limit):
    """A long clause must not crowd a shorter, independently supported one out of review."""
    parts = re.split(r"[,;?]|\s+và\s+", query, flags=re.I)
    if not 2 <= len(parts) <= limit + 2:
        return ()
    lines = [line for _, line in ranked]
    selected = []
    for part in parts:
        tokens = words(part)
        if len(set(tokens) - _STOP) < 3:
            continue
        matches = _rank(lines, tokens)
        if matches:
            line = matches[0][1]
            if len(_pairs(line.tokens) & _pairs(tokens)) >= 2 and line not in selected:
                selected.append(line)
    return selected if len(selected) >= 2 else ()


def lookup_evidence(hits, question, limit=6, *, scoped=False):
    """Return an exact (source, display) pair or candidate windows for verification."""
    query = question.partition(',')[2] if scoped and leading_section(question) else question
    if len({h.document_id for h in hits}) == 1:
        price = _period_price(hits, query)
        if price:
            return price, ()
    tokens = words(query)
    ranked = _rank(list(_lines(hits)), tokens)
    if not ranked:
        return None, ()
    best = ranked[0][0]
    unique = [quote for _, line in ranked if (quote := _literal(line, tokens))]
    clauses = _clause_matches(ranked, query, limit) if len({h.document_id for h in hits}) > 1 else ()
    if not clauses and len(unique) == 1 and unique[0].hit == ranked[0][1].hit:
        return (unique[0], unique[0].quote), ()
    groups = defaultdict(list)
    candidates = [*clauses, *(line for score, line in ranked if score >= best * .45)]
    for line in candidates:
        group = groups[line.hit.document_id]
        if len(group) >= limit or any(line.text in q.quote for q in group):
            continue
        quote = line.excerpt()
        if len(quote.quote) >= 24:
            group.append(quote)
    return None, tuple(g[i] for i in range(limit) for g in groups.values() if i < len(g))[:limit]


_DURATION = r"(?:giây|phút|giờ|ngày|tuần|tháng|năm)"
_DURATION_QUERY = re.compile(rf"\b(?:bao lâu|(?:bao nhiêu|mấy) {_DURATION})\b")
_DURATION_VALUE = re.compile(rf"\b\d+(?:[.,]\d+)? ({_DURATION})\b")


def duration_pair(question):
    """Two explicit duration fields about one numbered entity, without inference."""
    text = " ".join(question.casefold().split())
    if (len(text) > 180 or text.count(" và ") != 1 or len(re.findall(r"\d+", text)) != 1
            or not independent_question(question) or has_private_fields(question)
            or re.search(r"\b(?:so sánh|tính|chênh lệch|tổng|trừ|không|giải thích|trước đó|tại sao)\b", text)):
        return None
    parts = text.split(" và ")
    if all(len(_DURATION_QUERY.findall(part)) == 1 for part in parts):
        return parts
    return None


def numbered_explanation(question):
    """An explicit standalone request for one numbered record."""
    text = " ".join(question.casefold().split())
    if (not text.startswith("giải thích ") or len(text) > 180 or not independent_question(question)
            or len(re.findall(r"\d+", text)) != 1 or has_private_fields(question)
            or re.search(r"\b(?:so sánh|tổng hợp|liệt kê|ngoại trừ|trước đó|tại sao|vì sao)\b", text)):
        return None
    key = re.search(r"\b[^\W\d_]+ (\d{2,})\b", text)
    if key:
        from app.features.assistant.attribute_evidence import record_identifier
        return record_identifier(text, key[1])
    return None


def parallel_record(hits, key):
    """Only equivalent record layouts. Never drop competing rows or exception paragraphs."""
    if not key or len({h.document_id for h in hits}) != 1:
        return None
    rows = [(h, line.strip()) for h in hits for line in body(h.content).splitlines() if line.strip()]
    if len(rows) < 2 or any(len(line) > 420 for _, line in rows):
        return None
    identifier = re.compile(r"(?<!\w)" + re.escape(key) + r"(?!\w)", re.I)
    matches = [(h, line) for h, line in rows if identifier.search(line)]
    if len(matches) != 1:
        return None
    hit, line = matches[0]
    shape = re.sub(r"\d+", "#", line)
    if has_private_fields(line) or any(re.sub(r"\d+", "#", row) != shape for _, row in rows):
        return None
    return EvidenceQuote(hit, line)


def duration_record(hits, question):
    parts = duration_pair(question)
    if not parts:
        return ()
    key = re.search(r"\b[^\W\d_]+ \d+\b", parts[0])
    if not key or key.group().split()[0] in {"năm", "ngày", "tháng", "giờ", "phút", "giây", "tuần"}:
        return ()
    record = parallel_record(hits, key.group())
    if not record or not is_vietnamese_prose(record.quote):
        return ()
    line = record.quote
    values = _DURATION_VALUE.findall(line.casefold())
    if len(values) != 2 or len(re.findall(r"\d+", line)) != 3:
        return ()
    row_words = set(re.findall(r"\w+", line.casefold()))
    for part, unit in zip(parts, values):
        target = _DURATION_QUERY.search(part).group()
        if target != "bao lâu" and not target.endswith(" " + unit):
            return ()
        tokens = set(re.findall(r"\w+", part.replace(target, ""))) - {
            "tại", "ở", "trong", "được", "giữ", "khi", "thì", "phải", "là", "có", "cần"}
        if not tokens or not tokens.issubset(row_words):
            return ()
    return ((record, line),)
