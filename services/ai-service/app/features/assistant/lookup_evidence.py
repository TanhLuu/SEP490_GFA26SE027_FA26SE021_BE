"""Rank source lines for focused questions without sending entire books to the model."""
from collections import Counter, defaultdict
from dataclasses import dataclass
from math import log
import re

from app.core.vietnamese_policy import DOCUMENT_CODE
from app.features.knowledge.schemas import ContextHit

from app.features.assistant.assistant_grounding import body, words
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.measurement_evidence import measurement_question
from app.features.assistant.document_sections import leading_section
from app.features.assistant.policy_evidence import dated_payment_request, has_private_fields

_STOP = set(words('theo tài liệu trong bảng cho tôi hỏi là gì nào ai và của ở có được bao nhiêu '
                  'cho biết thì tại từ ngày vào số hãy về với những này đó một để'))
_COMPLEX = re.compile(r'\b(?:so sanh|liet ke|tat ca|toan bo|tong hop|giai thich|tai sao|vi sao|'
                      r'ngoai tru|truong hop|khong|thay doi|chenh lech|tinh tong)\b')


def standalone_lookup(question):
    """An explicit first-turn factual question needs retrieval, not a model rewrite."""
    text = ' '.join(words(question))
    if re.search(r'\b(?:tom tat|so sanh|liet ke|dich|giai thich|phan tich|tong hop|tai sao|vi sao|'
                 r'khac nhau|chenh lech|hay khong|va|hoac)\b', text):
        return False
    return bool(re.fullmatch(
        r'.+ (?:co phai .+ khong|(?:xu ly|lam) (?:ra sao|the nao|gi)|'
        r'(?:la |tinh theo )?(?:bao nhieu|muc nao|ngay nao|may gio))', text))


def field_question(question):
    """Standalone lookups in an explicit selection do not need a model rewrite."""
    if dated_payment_request(question) or measurement_question(question):
        return True
    text = ' '.join(words(question))
    if _COMPLEX.search(text) or re.search(r'\b(?:tom tat|dich|viet lai|thu nhat|thu hai)\b', text):
        return False
    return bool(re.search(r'\b(?:ma .+ la gi|ai (?:la nguoi|lam|truc|phu trach|tiep nhan) .+|'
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
    if len(unique) == 1 and unique[0].hit == ranked[0][1].hit:
        return (unique[0], unique[0].quote), ()
    groups = defaultdict(list)
    for score, line in ranked:
        if score < best * .45:
            break
        group = groups[line.hit.document_id]
        if len(group) == 2 or any(line.text in q.quote for q in group):
            continue
        quote = line.excerpt()
        if len(quote.quote) >= 24:
            group.append(quote)
    return None, tuple(g[i] for i in range(2) for g in groups.values() if i < len(g))[:limit]
