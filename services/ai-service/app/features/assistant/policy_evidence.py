"""Extract facts only when a short policy lookup has a literal source match."""
import re

from app.features.assistant.assistant_grounding import body, words
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.knowledge.temporal_evidence import canonical_date

_AMOUNT = re.compile(r'\d[\d.,]*\s*(?:đồng|VND|VNĐ)\b', re.I)
_DATE = re.compile(r'\b\d{1,2}/\d{1,2}/\d{4}\b')
_ANNUAL_FEE_VI = re.compile(
    r'Hội phí (?:thường niên|hằng năm) (?:áp dụng cho )?năm '
    r'(?P<year>\d{4}) (?:là |:\s*)(?P<amount>\d[\d.,]*\s*(?:đồng|VND|VNĐ))\.?', re.I)
_ANNUAL_FEE_EN = re.compile(
    r'(?:The )?annual (?:membership|member) (?:fee|dues) (?:for|in) '
    r'(?P<year>\d{4}) (?:is|are) (?P<amount>\d[\d.,]*\s*VND)\.?', re.I)
_OWNER_QUESTION = re.compile(r'ai (?:la )?(?:nguoi )?((?:phu trach|truong ban|tac gia) .+)')
_ACTUAL_LOOKUP = re.compile(r'\b(?:tai khoan|hoa don|giao dich|goi dang dung|da duoc hoan|kiem tra trang thai)\b')
_COMPARISON_OR_SUMMARY = re.compile(r'\b(?:so sanh|doi chieu|tom tat|tong hop)\b')
_PRIVATE_FIELDS = re.compile(r'\b(?:mat khau|ma otp|ma totp|api key|access token|so cccd|khoa rieng)\b')
_PACKAGE_SCOPE = re.compile(r'\b(?:goi|hang(?! (?:nam|thang|quy|tuan|ngay)\b))\b')
_EVENT_TIME = r'(?:dang co|hien co|dang dien ra|dang mo(?: dang ky)?|sap dien ra)'
_CURRENT_EVENT = re.compile(
    rf'(?:(?:danh sach )?su kien {_EVENT_TIME}(?: la gi| la su kien nao| nao)?'
    rf'|(?:hien(?: tai)?|bay gio) co (?:nhung )?su kien (?:gi|nao)'
    rf'|(?:co )?su kien (?:gi|nao) {_EVENT_TIME}(?: khong)?)'
    r'(?: cua hiep hoi| tren he thong| trong tai lieu)?')
_EVENT_NAME = re.compile(
    r'\b(chương trình|sự kiện)(?:\s*[:：]\s*|\s+)(?:[“"]([^”"\n]+)[”"]|([^.!?;,:()<>“”"\n]+))', re.I)
_EVENT_CLAUSE = re.compile(
    r'\s+(?:sẽ|đang|đã|được|diễn ra|diễn biến|bắt đầu|kết thúc|tại|vào|từ ngày|dành cho|do)\b', re.I)


def has_private_fields(text):
    return bool(_PRIVATE_FIELDS.search(' '.join(words(text))))


def policy_question(question):
    """Recognize explicit policy requests, leaving ambiguous intents to routing."""
    text = ' '.join(words(question))
    if _ACTUAL_LOOKUP.search(text) or _COMPARISON_OR_SUMMARY.search(text):
        return None
    if re.search(r'\bhuy\b', text) and re.search(r'\b(?:hoan phi|lay lai phi|tra lai phi)\b', text):
        dates = _DATE.findall(question)
        if (dates and all(canonical_date(value) for value in dates)
                and re.search(r'\b(?:truoc|sau|tu|dung) ngay\b', text)):
            return 'refund'
    if ('gia han' in text and 'gia nhap' in text):
        return None
    if re.search(r'\b(?:gia han|tiep tuc hoi vien)\b', text) and re.search(r'\bbao nhieu\b', text):
        return 'renewal'
    if re.search(r'\bphi gia nhap\b', text) and re.search(r'\b(?:bao nhieu|thi sao)\b', text):
        return 'joining_fee'
    if (_OWNER_QUESTION.fullmatch(text) and ' va ai ' not in text):
        return 'person'
    if re.fullmatch(r'hiep hoi(?: cua (?:chung ta|chung toi|minh))? (?:lam ve gi|hoat dong ve gi|co muc dich gi)', text):
        return 'purpose'
    if 'hoi phi' in text and re.search(r'\bnam \d{4}\b', text) and 'bao nhieu' in text:
        return 'table_fee'
    if (re.search(r'\b(?:gia nhap|vao hoi)\b', text)
            and re.search(r'\b(?:chuan bi|nop|giay to|ho so)\b', text)
            and not re.search(r'\b(?:phi|bao nhieu|khi nao|hieu luc)\b', text)):
        return 'application'
    return None


def _policy_sentences(hit):
    for sentence in re.split(r'(?<=[.!?])\s+|\n+', body(hit.content)):
        sentence = re.sub(r'\]\.?$', '', sentence.strip()).strip()
        if '[Chú thích:' in sentence:
            sentence = sentence.rpartition('[Chú thích:')[2].strip()
        normalized = ' '.join(words(sentence))
        if 24 <= len(sentence) <= 700 and not _PRIVATE_FIELDS.search(normalized):
            yield sentence, normalized


def current_event_question(question):
    return bool(_CURRENT_EVENT.fullmatch(' '.join(words(question))))


def document_event_mentions(hits):
    """Name events from approved text without inferring their current status."""
    matches = {}
    for hit in hits:
        for sentence, _ in _policy_sentences(hit):
            for match in _EVENT_NAME.finditer(sentence):
                kind, quoted, unquoted = match.groups()
                name = (quoted or _EVENT_CLAUSE.split(unquoted, maxsplit=1)[0]).strip()
                key = words(name)
                if not key or (not quoted and not name[0].isupper()) or key in {('mau',), ('minh', 'hoa')}:
                    continue
                matches.setdefault(key, (EvidenceQuote(hit, sentence), f'Tài liệu nhắc đến {kind.casefold()} “{name}”.'))
    return tuple(matches.values())


def _table_fee(hits, question):
    text = ' ' + ' '.join(words(question)) + ' '
    years = set(re.findall(r'\b(?:19|20)\d{2}\b', text))
    if len(years) != 1:
        return ()
    requested_year = years.pop()
    matches = {}
    for hit in hits:
        for row in body(hit.content).splitlines():
            cells = [cell.strip() for cell in row.split(' | ')]
            if len(cells) < 2 or has_private_fields(row):
                continue
            label, _, entity = cells[0].partition(': ')
            if (' '.join(words(label)) not in {'doanh nghiep', 'cong ty', 'don vi'} or not entity
                    or f" {' '.join(words(entity))} " not in text):
                continue
            columns = [cell.partition(': ') for cell in cells[1:]]
            if any(not re.fullmatch(r'hoi phi \d{4}', ' '.join(words(column))) for column, _, _ in columns):
                continue
            for column, _, value in columns:
                if ' '.join(words(column)) != f'hoi phi {requested_year}' or not _AMOUNT.fullmatch(value):
                    continue
                display = f'{label}: {entity}. Hội phí năm {requested_year}: {value}.'
                matches[display] = (EvidenceQuote(hit, row.strip()), display)
    return tuple(matches.values()) if len(matches) == 1 else ()


def exact_annual_fee_comparison(hits, question, document_ids):
    """Compare explicit annual fees from compact, complete source statements."""
    requested = ' '.join(words(question))
    years = set(re.findall(r'\b(?:19|20)\d{2}\b', requested))
    if (len(hits) < 2 or len(hits) != len(document_ids)
            or {hit.external_document_id for hit in hits} != set(document_ids)
            or not years
            or not re.match(r'(?:so sanh|doi chieu) (?:muc )?hoi phi(?: thuong nien| hang nam)? nam \d{4}\b', requested)
            or re.search(r'\b(?:chenh lech|gia nhap|gia han|hoan phi|phi tham du)\b', requested)):
        return ()
    passages, matched_years = [], set()
    for hit in hits:
        text = body(hit.content)
        vietnamese = _ANNUAL_FEE_VI.fullmatch(text)
        english = _ANNUAL_FEE_EN.fullmatch(text) if not vietnamese else None
        fact = vietnamese or english
        if not fact or fact['year'] not in years:
            return ()
        matched_years.add(fact['year'])
        display = text if vietnamese else f'Hội phí thường niên năm {fact["year"]}: {fact["amount"]}.'
        passages.append((EvidenceQuote(hit, text), display))
    return tuple(passages) if matched_years == years else ()


def exact_policy_passages(hits, question):
    """Return verbatim evidence plus its display text for one clear lookup."""
    kind = policy_question(question)
    if not kind:
        return ()
    if kind == 'table_fee':
        return _table_fee(hits, question)
    requested = ' '.join(words(question))
    if kind in {'joining_fee', 'renewal'} and _PACKAGE_SCOPE.search(requested):
        return ()
    owner = _OWNER_QUESTION.fullmatch(requested)
    matches = {}
    cutoffs = set()
    for hit in hits:
        for sentence, text in _policy_sentences(hit):
            if kind == 'person':
                if not re.match(r'(?:nguoi )?' + re.escape(owner[1]) + r' la \S', text):
                    continue
            elif kind == 'application':
                if (not re.search(r'\b(?:gia nhap|vao hoi)\b', text)
                        or not re.search(r'\b(?:phai nop|can nop|phai co|can co)\b', text)
                        or not re.search(r'\b(?:giay|ho so|don gia nhap)\b', text) or _AMOUNT.search(sentence)):
                    continue
            elif kind == 'renewal':
                if ('hoi phi gia han' not in text or 'gia nhap' in text or len(_AMOUNT.findall(sentence)) != 1
                        or _PACKAGE_SCOPE.search(text)):
                    continue
            elif kind == 'joining_fee':
                if ('hoi phi gia nhap' not in text or 'gia han' in text or len(_AMOUNT.findall(sentence)) != 1
                        or _PACKAGE_SCOPE.search(text)):
                    continue
            elif kind == 'purpose':
                if not re.match(r'hiep hoi .+\b(?:ho tro|ket noi|thuc day|phat trien|to chuc)\b', text):
                    continue
            elif kind == 'refund':
                dates = {canonical_date(value) for value in _DATE.findall(sentence)}
                if 'hoan phi' in text and not dates and re.search(r'\b(?:chi|tru|ngoai le|phu thuoc)\b', text):
                    return ()
                if (len(dates) != 1 or None in dates or 'hoan phi' not in text
                        or not re.search(r'\b(?:truoc|sau|tu|den) ngay\b', text)):
                    continue
                cutoffs.update(dates)
            matches.setdefault(text, (EvidenceQuote(hit, sentence), sentence))
    if kind == 'refund':
        return tuple(matches.values()) if len(cutoffs) == 1 and 1 <= len(matches) <= 2 else ()
    return tuple(matches.values()) if len(matches) == 1 else ()
