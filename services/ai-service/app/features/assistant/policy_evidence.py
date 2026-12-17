"""Extract facts only when a short policy lookup has a literal source match."""
import re

from app.features.assistant.assistant_grounding import body, words
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.knowledge.temporal_evidence import DATE, canonical_date

_AMOUNT = re.compile(r'\d[\d.,]*\s*(?:đồng|VND|VNĐ)\b', re.I)
_DATE = re.compile(r'\b\d{1,2}/\d{1,2}/\d{4}\b')
_ANNUAL_FEE_VI = re.compile(
    r'Hội phí (?:thường niên|hằng năm) (?:áp dụng cho )?năm '
    r'(?P<year>\d{4}) (?:là |:\s*)(?P<amount>\d[\d.,]*\s*(?:đồng|VND|VNĐ))\.?', re.I)
_ANNUAL_FEE_EN = re.compile(
    r'(?:The )?annual (?:membership|member) (?:fee|dues) (?:for|in) '
    r'(?P<year>\d{4}) (?:is|are) (?P<amount>\d[\d.,]*\s*VND)\.?', re.I)
_LEADER = r'(?:truong|pho) (?:ban|phong|nhom|to) [a-z ]{2,65}'
_OWNER_QUESTION = re.compile(r'ai (?:la )?(?:nguoi )?((?:phu trach|tac gia) .+|' + _LEADER + r')')


def _owner_role(text):
    match = _OWNER_QUESTION.fullmatch(text) or re.fullmatch('(' + _LEADER + ') la ai', text)
    return match[1] if match else None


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
    """Recognize explicit policy requests, leaving other questions to document retrieval."""
    text = ' '.join(words(question))
    if _ACTUAL_LOOKUP.search(text) or _COMPARISON_OR_SUMMARY.search(text):
        return None
    if 'ban to chuc' not in text and re.search(r'\bhuy\b', text) and re.search(r'\b(?:hoan phi|hoan bao nhieu|hoan tien|lay lai phi|tra lai phi)\b', text):
        dates = _DATE.findall(question)
        if (dates and all(canonical_date(value) for value in dates)
                and re.search(r'\b(?:truoc|sau|tu|dung) ngay\b', text)):
            return 'refund'
    if re.fullmatch(r'(?:(?:toi|minh|em) )?(?:can )?lien he (?:voi )?ai (?:de )?(?:duoc )?hoan phi', text):
        return 'person'
    if ('gia han' in text and 'gia nhap' in text):
        return None
    if re.search(r'\b(?:gia han|tiep tuc hoi vien)\b', text) and re.search(r'\bbao nhieu\b', text):
        return 'renewal'
    if re.search(r'\bphi gia nhap\b', text) and re.search(r'\b(?:bao nhieu|thi sao)\b', text):
        return 'joining_fee'
    if _owner_role(text) and ' va ai ' not in text:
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
        lines = body(hit.content).splitlines()
        # A two-column import without headers needs an explicit, unambiguous fee year.
        fee_heading = None
        for row in lines:
            if ' | ' not in row and row.strip():
                heading = ' '.join(words(row))
                fee_heading = re.fullmatch(r'(?:quy dinh )?hoi phi (?:nam )?(\d{4})', heading)
                continue
            cells = [cell.strip() for cell in row.split(' | ')]
            if len(cells) < 2 or has_private_fields(row):
                continue
            label, _, entity = cells[0].partition(': ')
            if (len(cells) == 2 and label == 'Cột A' and cells[1].startswith('Cột B: ')
                    and fee_heading and fee_heading[1] == requested_year
                    and entity and f" {' '.join(words(entity))} " in text
                    and _AMOUNT.fullmatch(cells[1].removeprefix('Cột B: '))):
                matches[row] = (EvidenceQuote(hit, row.strip()), row.strip())
                continue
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
    role = _owner_role(requested) or 'phu trach hoan phi'
    matches = {}
    cutoffs = set()
    for hit in hits:
        for sentence, text in _policy_sentences(hit):
            if kind == 'person':
                if not re.match(r'(?:nguoi )?' + re.escape(role) + r' la \S', text):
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
                if not dates.intersection(canonical_date(value) for value in _DATE.findall(question)):
                    return ()
                cutoffs.update(dates)
            matches.setdefault(text, (EvidenceQuote(hit, sentence), sentence))
    if kind == 'refund':
        return tuple(matches.values()) if len(cutoffs) == 1 and 1 <= len(matches) <= 2 else ()
    return tuple(matches.values()) if len(matches) == 1 else ()


_GROUP_DISCOUNT = re.compile(
    r'\b(?:doanh nghiệp|nhóm|đoàn|hội viên) đăng ký (?:từ|ít nhất) ([1-9]\d*) người(?: trở lên)? '
    r'được giảm ([1-9]\d?|100)% (?:phí tham dự|hội phí|phí đăng ký)\. '
    r'ưu đãi này chỉ (?:dành cho|áp dụng (?:cho|với)) hội viên chính thức\.', re.I)
_GROUP_QUESTION = re.compile(
    r'(?:khach ngoai hoi|hoi vien(?: chinh thuc)?|(?:toi |minh )?khong phai (?:la )?hoi vien) '
    r'dang ky (?:dung )?([1-9]\d{0,5}) nguoi (?:thi )?co duoc giam(?: (\d+))? khong')


_DATED_PAYMENT = re.compile(
    r'(?:vào )?ngày (\d{1,2}/\d{1,2}/\d{4})[ ,]+(nhận đủ tiền|thanh toán|nộp tiền) '
    r'(?:cho )?(gói [\w -]{1,60} \d{1,3} tháng) (?:thì )?(?:thu|đóng|phải trả|phải nộp) '
    r'bao nhiêu(?: và (?:tại|vì) sao)?[?.]?', re.I)
_REPLACEMENT = re.compile(
    r'^(?:Kể )?từ ngày (\d{1,2}/\d{1,2}/\d{4}), (?:mức thu|phí|giá) '
    r'(gói [\w -]{1,60} \d{1,3} tháng) là (\d[\d.,]* đồng), thay (?:cho )?(?:mức )?'
    r'\d[\d.,]* đồng(?: trong [^.\n]+)?\.', re.I | re.M)


_SIGNING_DATE = re.compile(r'\bký (?:hợp đồng )?(?:đúng )?(?:ngày )?(' + DATE.pattern + ')', re.I)
_RATE_EXCEPTION = re.compile(
    r'\b(?:ngoại lệ|ngoại trừ|trừ khi|riêng|chỉ áp dụng|tuy nhiên|không áp dụng)\b', re.I)
_RATE_CHANGE = re.compile(
    r'^(?:Đối với )?hợp đồng ký từ ngày (' + DATE.pattern + r'), '
    r'((?:giá thuê|giá|phí) ([\w -]{2,80}?)) (?:được )?điều chỉnh từ '
    r'(\d[\d.,]* đồng) (?:lên|xuống|thành) (\d[\d.,]* đồng)( mỗi \w+)?\.'
    r' Hợp đồng (?:đã )?ký trước ngày (' + DATE.pattern + r') giữ nguyên giá cũ(?: dù [^.\n]+)?\.',
    re.I | re.M)


def contract_rate_answer(question, hits):
    """Resolve one stated tariff transition only when both sides use the same signing cutoff."""
    signed_dates = _SIGNING_DATE.findall(question)
    if len(signed_dates) != 1 or not (signed := canonical_date(signed_dates[0])):
        return ()
    query = ' '.join(words(question))
    if (not re.search(r'\b(?:gia|phi)\b.*\bbao nhieu\b', query)
            or re.search(r'\b(?:khong|chua|truoc|sau|neu|tong|chenh lech|va|hay|giam|uu dai|coc|thue vat)\b', query)):
        return ()
    matches = {}
    for hit in hits:
        text_body = body(hit.content)
        for rule in _RATE_CHANGE.finditer(text_body):
            if ' ' + ' '.join(words(rule[3])) + ' ' not in ' ' + query + ' ':
                continue
            cutoff = canonical_date(rule[1])
            if not cutoff or cutoff != canonical_date(rule[7]) or has_private_fields(rule[0]):
                return ()
            # A restriction inside the tariff clause prevents deciding a rate.
            # Separate paragraphs may concern other benefits. Preserve them verbatim
            # and state only the base rate, without claiming eligibility for it.
            quote = rule[0]
            caveat = ''
            if _RATE_EXCEPTION.search(text_body):
                if _RATE_EXCEPTION.search(text_body[:rule.end()]) or not text_body[rule.end():].startswith('\n'):
                    return ()
                quote = text_body[rule.start():]
                if (len(quote) > 700 or has_private_fields(quote) or ' | ' in quote
                        or quote.count('\n') != 1 or '@' in quote or '://' in quote):
                    return ()
                caveat = '\n' + quote[len(rule[0]):].strip()
            rate = rule[4] if signed < cutoff else rule[5]
            basis = 'trước' if signed < cutoff else 'từ'
            label = rule[2][0].upper() + rule[2][1:]
            text = f'{label} là {rate}{rule[6] or ""} theo mức áp dụng cho hợp đồng ký {basis} ngày {rule[1]}.'
            if caveat:
                text = 'Theo quy định chung, ' + text[0].lower() + text[1:] + caveat
            matches[quote] = (EvidenceQuote(hit, quote), text)
    return tuple(matches.values()) if len(matches) == 1 else ()


def dated_payment_request(question):
    return _DATED_PAYMENT.fullmatch(question.strip())


def replacement_fee_answer(question, hits):
    """Use only an explicit replacement with a matching date basis and a single applicable rule."""
    request = dated_payment_request(question)
    if not request or not (paid := canonical_date(request[1])):
        return ()
    package = request[3].casefold()
    basis = 'căn cứ là ngày ' + request[2].casefold() + '.'
    found = {}
    for hit in hits:
        text = body(hit.content)
        for match in _REPLACEMENT.finditer(text):
            if match[2].casefold() != package:
                continue
            start = canonical_date(match[1])
            if not start:
                return ()
            if start > paid:
                continue
            paragraph, _, next_line = text[match.end():].partition('\n')
            if not next_line.casefold().startswith(basis):
                return ()
            quote = match[0] + paragraph + '\n' + next_line[:len(basis)]
            if (len(quote) > 700 or has_private_fields(quote)
                    or re.search(r'\b(?:ngoại trừ|trừ khi|đến hết|chỉ áp dụng|nếu)\b', quote, re.I)):
                return ()
            prefix = ''
            header, _, rest = hit.content.partition('\n')
            decision = re.search(r'\bQuyết định (?:số )?\d+(?:[/-][\w-]+)*', header, re.I)
            if (decision and header.startswith('[') and '›' in header and rest.startswith(quote)
                    and len(header) + len(quote) < 700 and not has_private_fields(header)):
                quote = header + '\n' + quote
                prefix = f'Theo {decision[0]}, '
            display = f'{prefix}{match[2]} áp dụng mức {match[3]} từ ngày {match[1]}. {next_line[:len(basis)]}'
            display = display[0].upper() + display[1:]
            found[quote] = (EvidenceQuote(hit, quote), display)
    return tuple(found.values()) if len(found) == 1 else ()


def group_discount_answer(question, hits):
    """Only evaluate a single, self-contained membership and headcount rule."""
    q = ' '.join(words(question))
    request = _GROUP_QUESTION.fullmatch(q)
    if not request or len(hits) != 1:
        return ()
    hit = hits[0]
    text = ' '.join(body(hit.content).split())
    rule = _GROUP_DISCOUNT.search(text)
    if not rule or (rule.start() and text[rule.start()-2:rule.start()] != '. '):
        return ()
    rest = text[:rule.start()] + text[rule.end():]
    if re.search(r'\b(?:giảm|ưu đãi|ngoại trừ|điều kiện|miễn|chiết khấu|khuyến mãi|áp dụng)\b', rest, re.I):
        return ()
    if request[2] and (request[2] != rule[2] or '%' not in question):
        return ()
    if not q.startswith('hoi vien'):
        result = 'Không được giảm vì ưu đãi chỉ dành cho hội viên chính thức.'
    elif int(request[1]) < int(rule[1]):
        result = f'Không được giảm vì chưa đủ {rule[1]} người.'
    else:
        result = f'Có, hội viên chính thức được giảm {rule[2]}% khi đăng ký từ {rule[1]} người trở lên.'
    match = re.search(r'\s+'.join(map(re.escape, rule.group().split())), hit.content)
    if not match:
        return ()
    return ((EvidenceQuote(hit, match.group()), result + ' Theo tài liệu: “' + rule.group() + '”'),)
