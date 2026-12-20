"""Reject unsupported direct lookups without treating a shared place name as evidence."""
import re

# Absence is conclusive only for narrow requests. Keep synonyms and explicit
# negative statements (e.g. "no warranty") eligible for normal verification.
_PENALTY = re.compile(
    r'\b(?:phạt|chế tài|bồi thường|bồi hoàn|khấu trừ|phụ phí|phí trễ|phí chậm|lãi chậm|'
    r'penalt(?:y|ies)|fines?|fined|sanctions?|damages|deduct\w*|surcharges?|late (?:fees?|charges?)|'
    r'interest|forfeit\w*|pénalit\w*|amendes?|multa\w*|straf\w*)\b', re.I)
_MONEY = re.compile(
    r'\b(?:giá|phí|tiền|chi phí|ngân sách|kinh phí|dự toán|miễn phí|triệu|tỷ|vnd|vnđ|usd|eur|gbp|'
    r'price|costs?|fees?|budget\w*|charges?|free|dollars?|euros?|prix|coût\w*|tarif\w*|gratuit\w*|'
    r'preis\w*|kosten\w*|gebühr\w*|precio\w*|cost[eo]\w*|presupuesto|importe|haushalt\w*)\b'
    r'|\d\s*(?:đồng|đ\b)|[€$₫£¥]', re.I)
_PHONE = re.compile(r'(?:\d[\s().+-]*){7,}|\b(?:điện thoại|sđt|hotline|phone|mobile|tel|téléphone|teléfono|telefon\w*)\b', re.I)
_DIRECTOR = re.compile(
    r'\b(?:giám đốc|lãnh đạo|người đứng đầu|director\w*|directeur\w*|directrice\w*|head|ceo|'
    r'manager|leitung|leiter\w*|direktor\w*|gerente|jefe)\b|\w+(?:leiterin|leiter|leitung)\b', re.I)
_MANAGER = re.compile(
    _DIRECTOR.pattern + r'|\b(?:quản lý|quản lí|quản trị|trưởng|phụ trách|điều hành|chịu trách nhiệm|'
    r'manag\w*|supervis\w*|respons\w*|in charge|oversees?|overseen|leads?|led by|runs?|operator\w*|'
    r'administ\w*|chief|coordinat\w*|caretaker|zuständig\w*|verantwort\w*|encargad\w*|gest\w+)\b', re.I)
_TAX_ID = re.compile(
    r'\b(?:thuế|mst|tax\w*|vat|tin|ein|gst\w*|fisc\w*|tva|steuer\w*|ust\w*|nif|cif|siret)\b'
    r'|(?:\d[\s.-]*){7,}', re.I)
_BUSINESS_CONTACT = re.compile(
    _TAX_ID.pattern + r'|\b(?:web(?:site)?|trang mạng|url|domain|tên miền|https?|www)\b|\b[\w-]+\.[a-z]{2,8}\b', re.I)
_STORAGE = re.compile(r'\b(?:[kmgtp]i?b|(?:kilo|mega|giga|tera|peta)?bytes?|dung lượng|capacity|storage size)\b', re.I)
_WARRANTY = re.compile(r'\b(?:bảo hành|warrant\w*|guarantee\w*|garant\w*|gewährleistung\w*)\b', re.I)
_COORDINATES = re.compile(
    r'\b(?:tọa độ|toạ độ|kinh độ|vĩ độ|coordinates?|latitude|longitude|gps|lat|lon|lng)\b'
    r'|\d\s*°|\d{1,3}[.,]\d{2,}\s*[,; /|]\s*[+-]?\d{1,3}[.,]\d{2,}', re.I)
_GENERIC_ROW = re.compile(r'^(?:cột|column)\s+[A-Z0-9]+\s*:', re.I)


def requested_fact(question):
    q = question.strip().casefold()
    if (len(q)<=300 and re.search(r'\b(?:tọa độ|toạ độ|kinh độ|vĩ độ)\b',q)
            and not re.search(r'\b(?:giải thích|tại sao|địa chỉ|so sánh|hoặc|tóm tắt)\b',q)):
        return _COORDINATES
    if 'bao nhiêu' in q and re.search(r'\b(?:[kmgtp]i?b|(?:kilo|mega|giga|tera|peta)bytes?)\b', q):
        return _STORAGE
    if ('bao nhiêu' in q and re.search(r'\b(?:tiền phạt|mức phạt|phạt bao nhiêu)\b', q)
            and not re.search(r'\b(?:và|hoặc|so sánh|giải thích)\b', q)):
        return _PENALTY
    # Multiple monetary fields can share one absence check. A shared subject
    # (site, device, service) alone cannot substantiate a price or budget.
    if (len(q) <= 300 and re.search(r'\b(?:giá mua|đơn giá|chi phí)\b', q)
            and re.search(r'\b(?:ngân sách|kinh phí|dự toán)\b', q) and 'bao nhiêu' in q):
        return _MONEY
    if (len(q) <= 180 and re.search(r'\b(?:mã số thuế|mã thuế|mst)\b', q)
            and re.search(r'\b(?:trang web|website|tên miền)\b', q)
            and not re.search(r'\b(?:hoặc|nếu|tại sao|giải thích|so sánh|điện thoại|email|địa chỉ trụ sở)\b', q)):
        return _BUSINESS_CONTACT
    if len(q) > 180 or re.search(r'\b(?:so sánh|tổng hợp|giải thích|tại sao|vì sao|nếu|hoặc|và)\b|[?;].+\w', q):
        return None
    if 'số điện thoại' in q or 'hotline' in q or re.search(r'\bsđt\b', q):
        return _PHONE
    if re.search(r'\b(?:mã số thuế|mã thuế|mst)\b', q):
        return _TAX_ID
    if re.search(r'\b(?:người quản l[ýí]|quản l[ýí] của|ai quản l[ýí])\b', q) and re.search(r'\b(?:ai|tên)\b', q):
        return _MANAGER
    if 'giám đốc' in q and re.search(r'\b(?:ai|tên)\b', q):
        return _DIRECTOR
    if 'bảo hành' in q and re.search(r'\b(?:thời hạn|thời gian|bao lâu|bao nhiêu|mấy)\b', q):
        return _WARRANTY
    if (re.search(r'\b(?:bao nhiêu|mấy tiền)\b', q)
            and re.search(r'\b(?:giá (?:mua|bán|thành|vé)|đơn giá|chi phí|ngân sách|kinh phí|dự toán|'
                          r'bao nhiêu (?:tiền|đồng|euro|usd|vnd))\b', q)):
        return _MONEY
    return None


def missing_fact(question, hits):
    """Only run on the full authorized set, before ranking or truncation."""
    fact = requested_fact(question)
    if not fact:
        return False
    for hit in hits:
        text = f"{getattr(hit, 'title', None) or ''}\n{hit.content}"
        if fact.search(text) or re.search(r'[^\u0000-\u024f\u1e00-\u1eff\W]', text):
            return False
    return True


def relevant_fact(question, excerpts):
    excerpts = tuple(excerpts)
    if excerpts and not re.search(r'\b(?:mã|code|id|định danh|ký hiệu)\b', question, re.I):
        # A metadata identifier cannot on its own substantiate a policy or an explanation.
        if all(re.fullmatch(r'[\s•*-]*(?:[\w-]+\s+){0,4}(?:code|id|identifier)\s*:\s*[\w.-]+',
                            excerpt.strip(), re.I) for excerpt in excerpts):
            return False
    fact = requested_fact(question)
    if not fact:
        return True
    for excerpt in excerpts:
        if fact.search(excerpt):
            return True
        if not _GENERIC_ROW.match(excerpt.strip()) and re.search(r'[^\u0000-\u024f\u1e00-\u1eff\W]', excerpt):
            return True
    return False
