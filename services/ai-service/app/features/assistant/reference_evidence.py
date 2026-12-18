"""Find precise textbook passages in already authorized chunks, regardless of subject."""
import re
import unicodedata
from app.core.vietnamese_policy import DOCUMENT_CODE, fold

from app.features.assistant.assistant_grounding import body
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.measurement_evidence import measurement_passages
from app.features.assistant.policy_evidence import has_private_fields


def _normal(text):
    return ' '.join(unicodedata.normalize('NFC', text).casefold().split())


def reference_request(question):
    text = _normal(question).rstrip('?.!')
    text = re.sub(r'^(?:hãy |cho tôi biết |cho tôi |nêu )', '', text)
    text = re.sub(r' trong (?:giáo trình|bài giảng|tài liệu)$', '', text)
    for kind, pattern in (
        ('formula', r'công thức (?:tính |của )?(.+?)(?: là gì)?(?: và (?:từng|các) (?:ký|kí) hiệu có nghĩa gì)?'),
        ('example', r'ví dụ (?:minh họa )?(?:về |cho )?(.+)'),
        ('unit', r'đơn vị (?:đo )?(?:của )?(.+?) là gì'),
        ('definition', r'(?:định nghĩa |khái niệm )?(.+?) là gì'),
        ('definition', r'(?:định nghĩa|khái niệm) (?:của |về )?(.+)'),
    ):
        match = re.fullmatch(pattern, text)
        if match:
            term = match[1]
            if (1 <= len(term.split()) <= 12 and re.fullmatch(r'[\w +()/.-]+', term)
                    and not re.search(r'\b(?:này|đó|trên|kia|và|hay|hoặc|không|theo|trong|còn)\b', term)):
                return kind, term
    return None


def _matches(kind, term, line):
    name = re.escape(term)
    if kind == 'example':
        return re.match(r'ví dụ (?:minh họa )?(?:về |cho )?' + name + r'\s*[:–-]\s*\S', line)
    if kind == 'unit':
        return re.search(r'\bđơn vị (?:đo )?(?:của )?' + name + r'(?: là |:\s*)\S', line)
    if kind == 'formula':
        return (re.match(r'(?:công thức (?:tính |của )?)?' + name + r'(?: được tính| tính bằng|\s*[:=])', line)
                and '=' in line)
    return re.match(name + r' (?:là|được định nghĩa là|được hiểu là) \S', line)


def table_request(question):
    """Only bind a column and row when they account for the entire request."""
    text = _normal(question).rstrip('?.!')
    match = re.fullmatch(r'(.{1,90}?) (?:tại|của|ở) (.{1,100}?) (?:là )?(?:bao nhiêu|gì)', text)
    if not match or re.search(r'\b(?:và|hoặc|so sánh|chênh lệch|tổng cộng|trung bình của)\b', text):
        return None
    return match[1], match[2]


def table_followup(question, previous):
    prior = table_request(previous or '')
    match = re.fullmatch(r'còn ([\w .-]{1,100}?) thì sao[?]?', question.strip(), re.I)
    if not prior or not match:
        return None
    column, row = prior
    # Only carry over the requested field, never the old value or a new topic.
    if len(row.split()) < 2 or _normal(match[1]).split()[:1] != row.split()[:1]:
        return None
    return f'{column} tại {match[1]} là bao nhiêu?'


def code_evidence(hits, question):
    """Narrow a unique identifier to its original sentence, still subject to model review."""
    codes = set(DOCUMENT_CODE.findall(question))
    if len(codes) != 1 or re.search(r'\b(?:và|trừ|không|so sánh|tất cả|liệt kê)\b', question, re.I):
        return ()
    code = codes.pop()
    matches = {}
    for hit in hits:
        for line in body(hit.content).splitlines():
            if code not in DOCUMENT_CODE.findall(line):
                continue
            if '|' in line or has_private_fields(line) or re.search(
                    r'\b(?:except|unless|however|replaced|ngoại trừ|trừ khi|tuy nhiên|thay thế)\b', line, re.I):
                return ()
            for sentence in re.split(r'(?<=[.!?])\s+', line):
                if code not in DOCUMENT_CODE.findall(sentence):
                    continue
                if not 24 <= len(sentence) <= 700 or set(DOCUMENT_CODE.findall(sentence)) != {code}:
                    return ()
                matches[hit.document_id, sentence] = EvidenceQuote(hit, sentence)
                if len(matches) > 1:
                    return ()
    return tuple(matches.values())


def _obligation_pattern(query):
    """Require both the action and its object or actor in the source sentence."""
    incident = re.fullmatch(
        r'(?:khi )?([\w ]{3,50}?) (?:ở|tại) ([\w ]{2,50}?) (?:thì )?(?:xử lý|làm) (?:ra sao|thế nào|gì)', query)
    if incident:
        return (rf'(?:ở|tại) {re.escape(incident[2])}, khi {re.escape(incident[1])}, '
                rf'[\w ]{{2,50}} (?:phải|cần) [\w ,\-]{{3,300}}[.]?')
    deadline = re.fullmatch(
        r'([\w ]{1,60}) phải (giao|bàn giao|nộp|gửi|hoàn thành) (?:trước |vào )?'
        r'(?:ngày nào|khi nào|thời điểm nào)', query)
    if deadline:
        action = r'(?:bàn )?giao' if deadline[2] == 'giao' else deadline[2]
        return rf'(?:thời )?hạn {action} {re.escape(deadline[1])} là (?:ngày )?\d{{1,2}}/\d{{1,2}}/\d{{4}}[.]?'
    papers = re.fullmatch(
        r'(?:muốn |để )?(?:vào )?([\w ]{2,40}) (?:cần|phải) (?:xuất )?trình (?:giấy tờ gì|giấy tờ nào)', query)
    if papers:
        return rf'(?:bạn|người|khách) {re.escape(papers[1])} (?:phải|cần) xuất trình [\w ]{{2,100}}[.]?'
    return None


def _field_sentence(hits, question):
    """Accept a single verbatim statement matching the full requested label."""
    query = _normal(question).rstrip('?.!')
    if re.search(r'\b(?:không|ngoại trừ|trừ khi|tất cả|so sánh|tại sao|nếu|theo)\b', query):
        return ()
    unaccented = query.startswith('ai phu trach ') and query == fold(query)
    count = re.fullmatch(r'(?:điểm|trạm|khu vực) ([\w ]{2,50}) ghi nhận bao nhiêu ([\w ]{2,70})', query)
    price = re.fullmatch(r"((?:(?:học|hội|chi|lệ) )?(?:phí|giá) [\w -]{2,54}?) (?:là )?bao nhiêu", query)
    date = re.fullmatch(r"((?:hạn nộp|hạn chót|ngày mở|ngày kết thúc|ngày đóng) [\w -]{2,54}?) (?:là )?(?:ngày nào|khi nào|gì)", query)
    place = re.fullmatch(r"(địa điểm [\w -]{2,54}?) (?:là gì|ở đâu)", query)
    duration = re.fullmatch(
        r"((?:phiếu|biên bản|hồ sơ|mẫu|đơn hàng|hợp đồng) (?:mã )?[a-z]{2,8}[-_]?\d{3,12}) "
        r"(cần|mất) bao nhiêu (phút|giờ|ngày|giây)( để [\w -]{2,55})?", query)
    if duration:
        # A separate correction or a second mention can qualify the literal duration.
        code = duration[1].split()[-1]
        token = re.compile(rf"(?<!\w){re.escape(code)}(?!\w)", re.I)
        if sum(len(token.findall(hit.content)) for hit in hits) != 1 or any(
                re.search(r"\b(?:đính chính|thay thế|điều chỉnh|ngoại lệ|trừ khi|hết hiệu lực)\b", h.content, re.I)
                for h in hits):
            return ()
        pattern = (re.escape(duration[1]) + " " + duration[2] + r" \d+ "
                   + duration[3] + re.escape(duration[4] or "") + r"[.]?")
    elif date:
        pattern = re.escape(date[1]) + r"(?: là|:) (?:ngày )?\d{1,2}/\d{1,2}/\d{4}[.]?"
    elif place:
        pattern = re.escape(place[1]) + r"(?: là|:) [\w -]{2,54}[.]?"
    elif price:
        # Only extract explicit unit prices. General fees still require full review.
        if any(re.search(r"\b(?:ngoại lệ|ngoại trừ|miễn phí|giảm phí|trừ khi|thay thế|hết hiệu lực|áp dụng từ)\b",
                         hit.content, re.I) for hit in hits):
            return ()
        pattern = re.escape(price[1]) + r"(?: là|:) \d[\d.,]* (?:đồng|vnđ|vnd) (?:mỗi|một) \w+[.]?"
    elif count:
        pattern = (rf'(?:biên bản |báo cáo )?(?:tại )?(?:điểm |trạm |khu vực )?{re.escape(count[1])}'
                   rf' ghi nhận \d+ {re.escape(count[2])}[.]?')
    elif query.startswith('ai '):
        predicate = re.escape(query[3:])
        pattern = rf'(?:ông|bà|anh|chị) [\w ]{{2,60}} {predicate}[.!]?'
        if unaccented:
            pattern = fold(pattern)
    elif query.endswith(' là gì'):
        pattern = re.escape(query.removesuffix(' là gì')) + r' là [a-z]{1,10}[-_]?\d{1,16}[.]?'
    elif query.endswith(' lúc mấy giờ'):
        pattern = re.escape(query.removesuffix(' mấy giờ')) + r' \d{1,2}[:h]\d{2}[.]?'
    else:
        pattern = _obligation_pattern(query)
        if not pattern:
            return ()
    found = {}
    for hit in hits:
        for line in body(hit.content).splitlines():
            if '|' in line or has_private_fields(line):
                continue
            for sentence in re.split(r'(?<=[.!?])\s+', line):
                candidate = _normal(sentence)
                if 12 <= len(sentence) <= 500 and re.fullmatch(pattern, fold(candidate) if unaccented else candidate):
                    if re.search(r'\b(?:ngoại trừ|trừ khi|chỉ khi|thay thế|hết hiệu lực|tuy nhiên)\b', line, re.I):
                        return ()
                    if re.search(r'\b(?:không|chưa|riêng)\b',
                                 sentence if count or fold(query).startswith('ai phu trach ') else line, re.I):
                        return ()
                    found[hit.document_id, sentence] = (EvidenceQuote(hit, sentence), sentence)
    return tuple(found.values()) if len(found) == 1 else ()


def field_passages(hits, question):
    parts = re.split(r'\s+và\s+', question, flags=re.I)
    if len(parts) == 1:
        return _field_sentence(hits, question)
    if len(parts) > 5:
        return ()
    if _normal(question).startswith('ai phụ trách '):
        # A combined department name may itself contain "và".
        if _field_sentence(hits, question):
            return ()
        parts = [parts[0]] + [p if _normal(p).startswith('ai ') else 'ai phụ trách ' + p for p in parts[1:]]
    answers = [_field_sentence(hits, part) for part in parts]
    if not all(answers) or len({a[0][1] for a in answers}) != len(parts):
        return ()
    return tuple(a[0] for a in answers)


def _cell_matches(hits, question):
    """Resolve a row and a column together only when they explain the whole question."""
    request = table_request(question)
    if not request:
        return ()
    requested_column, requested_row = request
    matches = {}
    for hit in hits:
        header = None
        lines = body(hit.content).splitlines()
        for index, line in enumerate(lines):
            if '|' not in line or not line.strip():
                header = None
                continue
            cells = [cell.strip() for cell in line.strip().strip('|').split('|')]
            if len(cells) < 2 or any(not cell for cell in cells):
                continue
            # Word may expose an unmarked header as ordinary positional cells.
            # Match against the original labels, keeping the unmodified proof.
            positional = all(re.match(r'^Cột [A-Z]+: ', cell) for cell in cells)
            if positional:
                cells = [cell.split(': ', 1)[1] for cell in cells]
            if not positional and all(': ' in cell for cell in cells):
                labels, values = zip(*(cell.split(': ', 1) for cell in cells))
                proof = line
                header = None
            elif header is None or len(header[0]) != len(cells):
                header = cells, index
                continue
            else:
                labels, heading = header
                if index - heading > 40:
                    continue
                values = cells
                proof = '\n'.join(lines[heading:index + 1])
            if len(proof) > 700 or has_private_fields(proof):
                continue
            if _normal(values[0]) != requested_row:
                continue
            # Merged headers have paths such as "Năm 2025 / Doanh thu".
            # Short names are safe only if they identify exactly one column.
            columns = [(key, value) for key, value in zip(labels[1:], values[1:])
                       if requested_column in {_normal(key), _normal(key.rsplit(' / ', 1)[-1])}]
            if len(columns) > 1:
                return ()
            if not columns:
                continue
            label, value = columns[0]
            reading = 'ô này để trống.' if value == '[trống]' else value
            display = f'{label} ({values[0]}): {reading}'
            matches[hit.document_id, display] = EvidenceQuote(hit, proof), display
    return tuple(matches.values())


def compare_code(hits, question):
    """Require the same explicit identifier and a unique factual line per source."""
    codes = set(DOCUMENT_CODE.findall(question))
    if len(codes) != 1 or not _normal(question).startswith('so sánh '):
        return ()
    code = codes.pop()
    prompt = _normal(question.replace(code, ''))
    if re.search(r'\b(?:chênh lệch|tính|phần trăm|vì sao|tại sao|nguyên nhân)\b', prompt):
        return ()
    attribute = _normal(question).partition(code.casefold())[0].removeprefix('so sánh ').partition(' của ')[0]
    terms = set(re.findall(r'\w+', attribute))
    if not terms:
        return ()
    matches = {}
    for hit in hits:
        for line in body(hit.content).splitlines():
            if code not in DOCUMENT_CODE.findall(line):
                continue
            matched = terms.intersection(re.findall(r'\w+', _normal(line)))
            if (len(matched) < min(2, len(terms))
                    or has_private_fields(line) or len(line) > 700 or '|' in line
                    or not re.search(r'\d', line.replace(code, ''))):
                return ()
            if hit.document_id in matches and matches[hit.document_id][1] != line:
                return ()
            matches[hit.document_id] = EvidenceQuote(hit, line), line
    return tuple(matches.values()) if len(matches) == len({h.document_id for h in hits}) else ()


def reference_passages(hits, question, *, cell_limit=1):
    measurement = measurement_passages(hits, question)
    if measurement:
        return measurement if len(measurement) <= cell_limit else ()
    request = reference_request(question)
    cells = _cell_matches(hits, question)
    if cells:
        return cells if len(cells) <= cell_limit else ()
    if not request:
        return ()
    kind, term = request
    if kind == 'definition' and term.startswith('mã ') and ' của ' in term:
        field, title = term.split(' của ', 1)
        selected = {h.document_id for h in hits if title in _normal(h.title or '') or title in _normal(h.content)}
        if len(selected) == 1:
            hits, term = [h for h in hits if h.document_id in selected], field
    found = {}
    for hit in hits:
        for line in body(hit.content).splitlines():
            line = line.strip()
            if not line or len(line) > 700 or has_private_fields(line):
                continue
            normalized = _normal(line)
            if not _matches(kind, term, normalized):
                continue
            if kind == 'formula' and 'hiệu' in question.casefold() and 'trong đó' not in normalized:
                continue
            # Do not repeat unrelated instructions or identifiers after a code definition.
            first = re.split(r'(?<=[.!?])\s+', line, maxsplit=1)[0]
            if (kind == 'definition' and first != line
                    and re.fullmatch(re.escape(term) + r' là [a-z]{1,10}[-_]?\d{1,16}[.]?', _normal(first))
                    and not re.search(r'\b(?:thay thế|tuy nhiên|hết hiệu lực|ngoại trừ|đổi thành)\b', normalized)):
                line = first
            found[hit.document_id, normalized] = (EvidenceQuote(hit, line), line)
            if len(found) > 1:
                # Let synthesis handle disagreements and attribute each source.
                return ()
    return tuple(found.values())
