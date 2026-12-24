"""Bounded Vietnamese-only prose policy, with explicit terminology and name exceptions.

No model call decides whether its own output is permitted. A capital letter or
quotation marks alone never exempt an English sentence. is_vietnamese_prose keeps
foreign words to TERMS and names; mostly_vietnamese only asks which language a
sentence is written in, so a question or answer may name any drug, disease,
product or technical term of any document.
"""
import re
import unicodedata

TERMS = (
    'studio', 'micro', 'microphone', 'camera', 'container', 'album', 'pallet', 'cabin', 'euro', 'sprint', 'deployment', 'Scrum', 'backlog',
    'API Gateway', 'Web App', 'Blue-Green', 'KLOC', 'k6', 'JMeter', 'Locust',
    'MB', 'GB', 'KB', 'TB', 'MiB', 'GiB', 'KiB', 'TiB', 'megabyte', 'gigabyte', 'terabyte', 'decibel',
    'oxit', 'oxide', 'axit', 'bazơ', 'ion', 'anion', 'cation', 'electron', 'proton', 'neutron',
    'clorua', 'sunfat', 'cacbonat', 'canxi', 'natri', 'kali', 'magiê',
    'độ C', 'độ F', 'Celsius', 'Fahrenheit',
    'coban', 'cobalt', 'niken', 'nickel', 'silic', 'silicon', 'cacbon', 'carbon', 'graphit',
    'polymer', 'polime', 'composite', 'ceramic', 'laser', 'radar', 'sonar', 'photon',
    'protein', 'enzyme', 'enzym', 'lipid', 'glucose', 'ADN', 'DNA', 'ARN', 'RNA',
    'ampe', 'am pe', 'vôn', 'oát', 'watt', 'kilowatt', 'joule', 'newton', 'pascal',
    'hertz', 'mét', 'milimét', 'centimét', 'kilômét', 'mol', 'radian', 'kWh', 'MHz', 'kHz',
    'artificial intelligence', 'machine learning', 'deep learning', 'random forest',
    'fine-tuning', 'fine tuning',
    'logistic regression', 'natural language processing', 'retrieval augmented generation',
    'search engine optimization', 'customer relationship management',
    'enterprise resource planning', 'business intelligence', 'business to business',
    'business to consumer', 'digital marketing', 'e commerce', 'e-commerce',
    'big data', 'data analytics', 'data mining', 'cloud computing',
    'integration test', 'unit test', 'load test', 'stress test', 'performance test',
    'blue green', 'blue-green', 'zero downtime', 'single sign on',
    'AI', 'API', 'SaaS', 'CRM', 'ERP', 'B2B', 'B2C', 'KPI', 'OKR', 'SEO', 'RAG', 'ESG',
    'RF', 'LR', 'AUC', 'ROC', 'NLP', 'LLM', 'LLMs', 'GPU', 'CPU', 'RAM', 'IoT',
    'HTTP', 'HTTPS', 'URL', 'URI', 'HTML', 'CSS', 'JSON', 'XML', 'JWT', 'HMAC',
    'SQL', 'NoSQL', 'TCP', 'IP', 'DNS', 'TLS', 'SSL', 'SDK', 'MFA', 'OTP', 'TOTP', 'QR',
    'API key', 'access token', 'refresh token', 'private key',
    'CI/CD', 'CI', 'CD', 'UI', 'UX', 'PDF', 'TXT', 'DOC', 'DOCX', 'UTF-8',
    'backend', 'frontend', 'server', 'client', 'database', 'cache', 'token',
    'prompt', 'model', 'dataset', 'outbox', 'inbox', 'schema', 'tenant',
    'email', 'e-mail', 'file', 'website', 'web', 'mobile', 'online', 'offline',
    'internet', 'wifi', 'wi-fi', 'marketing', 'logistics', 'fintech', 'blockchain',
    'startup', 'workshop', 'webinar', 'networking', 'check-in', 'checkin',
    'BizConnect', 'PayOS', 'VietQR', 'OpenAI', 'ChatGPT', 'Claude', 'Ollama',
    'Qwen', 'Google', 'Google Cloud', 'Amazon', 'Microsoft', 'Apple', 'Facebook', 'LinkedIn', 'Zalo',
    'AA/Staff', 'AA', 'SA', 'Swagger', 'Pull Request', 'Pull Requests', 'Row-Level Security', 'RLS', 'GitHub', 'GitLab', 'Android', 'iOS', 'Flutter', 'Dart', 'Python', 'Java', 'JavaScript',
    'TypeScript', 'React', '.NET', 'EF Core', 'MediatR', 'PostgreSQL', 'Redis',
    'RabbitMQ', 'Docker', 'Traefik', 'Cloudflare', 'Tailscale', 'FCM',
    'VCCI', 'BNI', 'SME', 'SMEs', 'HUBA', 'FPT', 'TP', 'HCM', 'TNHH', 'CTCP',
    'NĐ', 'CP', 'QĐ', 'TT', 'BTC', 'UBND', 'HĐQT', 'ISO', 'IEC', 'WTO',
    'ASEAN', 'EU', 'US', 'UK', 'UN', 'ID', 'CO', 'CQ',
    'v.v.', 'v/v', 'ThS', 'TS', 'PGS', 'GS', 'ĐH', 'DN', 'DNNVV', 'CNTT',
    'TMĐT', 'SXKD', 'HĐND', 'NQ', 'VPCP', 'BKHĐT', 'BCT', 'XNK', 'HTX',
    'BCH', 'CLB', 'ĐKKD', 'GPKD', 'MST', 'ĐKDN', 'ĐVT', 'STT', 'CCCD',
    'VND', 'VNĐ', 'USD', 'EUR', 'euro', 'kg', 'km', 'mm', 'cm', 'ha',
)
_TERM = re.compile(r'(?<![\w])(?:' + '|'.join(re.escape(term) for term in sorted(TERMS, key=len, reverse=True)) + r')(?![\w])', re.I)
_TOKEN = re.compile(r'[^\W\d_]+', re.UNICODE)
DOCUMENT_CODE = re.compile(r'\b[A-Z]{1,10}[-_]?\d{1,16}(?:[A-Z]{1,8}\d{1,16}){0,2}(?:[-_][A-Z0-9]{1,10}){0,3}\b')
_PERCENTILE = re.compile(r'\bp(?:100|[1-9]?\d(?:\.\d+)?)\b', re.I)
_COLUMN = re.compile(r'\[cột [A-Z]{1,3}\]')
_REFERENCE = re.compile(r'https?://[^\s<>]+|[\w.+-]+@[\w.-]+\.[A-Za-z]{2,}|\b[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}\b', re.I)
_LABEL = re.compile(r'^[\t ]*(?:[a-zđ]|[IVXLCDM]+)[.)][\t ]+|'
    r'\b(?:điểm|mục)\s+[a-zđ](?=[\s,.;:)]|$)|'
    r'\b(?:chương|phần|mục)\s+[IVXLCDM]+(?=[\s,.;:)]|$)', re.M | re.I)
_SYLLABLE = re.compile(r'^(?:ngh|ng|nh|gh|gi|ch|tr|th|ph|kh|qu|[bcdghklmnpqrstvx])?'
    r'(?:uye|ieu|yeu|oai|oao|oay|oeo|uai|uao|uay|uoi|uou|uyu|uya|'
    r'ai|ao|au|ay|eo|eu|ia|ie|iu|oa|oe|oi|oo|ua|ue|ui|uo|uy|uu|ye|[aeiouy])'
    r'(?:ch|ng|nh|[cmnptk])?$')
# These common prose words are not names, including when an entire sentence is title-cased.
_PROSE = frozenset(('the this these those that a an is are was were be been being '
    'i you we they he she it my your our their his her its can could should would must '
    'will shall may might have has had do does did not no yes and or but because '
    'with without from into about according under between during before after '
    'please hello goodbye thanks thank welcome summarize summarise summary explain '
    'translate compare describe show provide provides submit submits require requires '
    'required requirement requirements annual monthly yearly membership member members '
    'association associations company companies business businesses policy policies '
    'benefit benefits fee fees payment payments refund refunds document documents '
    'registration application applications approval approved rejected eligible eligibility '
    'prohibited allowed forbidden deadline important information content contents '
    'main details detail financial review instructions instruction terms conditions '
    'applies apply complete completion available unavailable all every only never '
    'each other another following include includes included ensure contact support '
    'correct wrong error read write answer question questions process procedure').split())
_NAME_HEAD = re.compile(r'(?:công ty|tập đoàn|doanh nghiệp|hiệp hội|tổ chức|trường|chương trình|sự kiện|dự án|'
    r'\b(?:phòng thí nghiệm|phòng|(?:thông số|công suất|khối lượng|kích thước)(?: của)?|trung tâm|nhà máy|thư viện|thiết bị|cảm biến|máy thu|máy phát|sản phẩm|nhãn hiệu|thương hiệu|dòng máy|mẫu máy|tàu|hãng)|'
    r'\btại|\bở|cơ sở|ông|bà|anh|chị|tác giả|người phụ trách|họ tên|họ và tên|tên riêng|tên doanh nghiệp)\s*[:：]?\s*["“]?$', re.I)
_ENGLISH_PHRASE = re.compile(r'\b(?:i am|i can|i go|i will|i have|i need|can i|can you|he is|he can|she is|it is|it can|we are|we can|you are|you can|they are|they can|this is|there is|there are|do not|good morning|how to)\b', re.I)


def fold(word):
    return ''.join(c for c in unicodedata.normalize('NFD', word.casefold().replace('đ', 'd'))
                   if not unicodedata.combining(c))


def vietnamese_word(word):
    return bool(_SYLLABLE.fullmatch(fold(word)))


def _blank(match):
    return ' ' * len(match.group())


def _names(text):
    tokens = list(_TOKEN.finditer(text))
    spans = []
    index = 0
    while index < len(tokens):
        first = tokens[index]
        end = index
        # Sentence punctuation/newlines terminate a name, not arbitrary quoted paragraphs.
        while end < min(index + 8, len(tokens)):
            token = tokens[end]
            word = token.group()
            if end > index and not re.fullmatch(r"(?:[ \t\-]+|['’])", text[tokens[end-1].end():token.start()]):
                break
            if not word[0].isupper() or word.casefold() in _PROSE:
                break
            end += 1
        if end > index:
            preceded = bool(_NAME_HEAD.search(text[max(0, first.start()-80):first.start()]))
            # A short coordinated name may share its introducer with the previous name.
            if spans and not preceded:
                previous_start, previous_end = spans[-1]
                preceded = bool(_NAME_HEAD.search(text[max(0, previous_start-80):previous_start])
                                and re.fullmatch(r'[ \t]+(?:và|hoặc|với|cho)[ \t]+',
                                                 text[previous_end:first.start()], re.I))
            words = [token.group() for token in tokens[index:end]]
            # Unintroduced foreign names need multiple name-shaped parts; one
            # unknown capitalized prose word is not automatically a proper name.
            if preceded or len(words) >= 2 and not all(word.isupper() for word in words):
                spans.append((first.start(), tokens[end-1].end()))
            index = end
        else:
            index += 1
    value = list(text)
    for start, end in spans:
        value[start:end] = ' ' * (end-start)
    return ''.join(value)


_RATIO = re.compile(r'(?<!\w)(?:km|cm|mm|m|kg|g|mg|mol|N|J|W)/(?:s|ms|h|min|m|cm|kg|L|l)(?:[²³]|\^?[23])?(?!\w)')
_MATH_ATOM = r'√?\(*\s*(?:[A-Za-z]|[0-9]+)(?:_[A-Za-z0-9])?\)*'
_EQUATION = re.compile(rf'(?<!\w)[A-Za-z](?:_[A-Za-z0-9])?\s*=\s*{_MATH_ATOM}(?:\s*[-+*/×÷·^−]\s*{_MATH_ATOM})*(?!\w)')
_OPERATOR = re.compile(
    r'(?<!\w)(?:[A-Za-z]\s*=\s*)?[∑∫∏∬∮](?:_\([A-Za-z0-9=+−. -]{1,24}\))?'
    r'(?:\^\([A-Za-z0-9=+−. -]{1,24}\))?\s*(?:[A-Za-z]|\([A-Za-z0-9_ +*/^−.-]{1,80}\))(?!\w)')
_MATRIX = re.compile(r'(?<!\w)(?:[A-Za-z]\s*=\s*)?\[\[[\d.,+\-− \[\]]{1,700}\]\]')


def equations(text):
    """Preserve case, operand order, operators and grouping when checking a quote."""
    return {re.sub(r'\s+', '', match[0]) for pattern in (_EQUATION, _OPERATOR, _MATRIX)
            for match in pattern.finditer(text)}


def _without_notation(text):
    text = _RATIO.sub(_blank, text)
    text = _MATRIX.sub(_blank, _OPERATOR.sub(_blank, text))
    symbols = {c for expression in _EQUATION.findall(text) for c in expression if c.isalpha()}
    if not symbols:
        return text
    # Keep explanations of single-letter variables readable without admitting English sentences.
    return re.sub(r'\b[' + ''.join(sorted(symbols)) + r']\b', _blank, _EQUATION.sub(_blank, text))


# Function words show that a clause is English grammar, not a borrowed term.
_ENGLISH_GRAMMAR = frozenset(('the this these those that is are was were be been being you we they he she it my '
    'your our their his her its can could should would must will shall might have has had does did not and or '
    'but because with without from into about according under between during before after please of for in by '
    'as if how what when where why who which there explain describe summarize translate').split())
_SENTENCE = re.compile(r'[.!?;:\n]+(?=\s|$)|\n')
_QUOTED = re.compile(r'"[^"\n]{1,80}"|“[^”\n]{1,80}”|\'[^\'\n]{1,80}\'|‘[^’\n]{1,80}’')


def _marked(word):
    return fold(word) != word.casefold()


def mostly_vietnamese(text):
    """Each sentence is written in Vietnamese; the foreign terms it mentions do not matter.

    A sentence is refused when it uses another script, when an English clause of three or more
    words (with English grammar) appears in it, or when foreign words outweigh the accented Vietnamese ones.
    """
    text = unicodedata.normalize('NFC', text)
    # MICRO SIGN and the ordinal indicators are letters without a script in their name ("3.500 µS/cm", "Nº").
    if any(not re.search(r'LATIN|GREEK|MICRO SIGN|ORDINAL', unicodedata.name(c, ''))
           for token in _TOKEN.finditer(text) for c in token.group()):
        return False
    text = _REFERENCE.sub(_blank, _without_notation(text))
    if _ENGLISH_PHRASE.search(_QUOTED.sub(_blank, text)):
        return False
    accented = any(_marked(token.group()) for token in _TOKEN.finditer(text))
    if not accented and not is_vietnamese_prose(text):
        # "pin lithium tu xa bao nhieu": typed without accents, most words still have a Vietnamese shape
        # and none is an English function word.
        found = [token.group().casefold() for token in _TOKEN.finditer(_TERM.sub(_blank, text))]
        native = [word for word in found if vietnamese_word(word)]
        return (len(native) >= 3 and len(native) * 5 >= len(found) * 3
                and not any(word in _ENGLISH_GRAMMAR and word not in native for word in found))
    for sentence in _SENTENCE.split(text):
        plain = _TERM.sub(_blank, _QUOTED.sub(_blank, sentence))
        # Commas separate listed terms ("authorization code, implicit, client credentials"); they are not one clause.
        found = [token.group() if token.group() not in ',()/' else None
                 for token in re.finditer(r'[^\W\d_]+|[,()/]', plain) if len(token.group()) > 1 or token.group() in ',()/']
        native = [word is None or _marked(word)
                  or (vietnamese_word(word) and word.casefold() not in _ENGLISH_GRAMMAR) for word in found]
        run = grammar = longest = 0
        for word, local in zip(found, native):
            if local:
                run = grammar = 0
                continue
            run, grammar = run + 1, grammar + (word.casefold() in _ENGLISH_GRAMMAR)
            if run >= 3 and grammar:
                return False
            longest = max(longest, run)
        foreign = [word for word, local in zip(found, native) if not local]
        # A bare list of names ("Dengue, Zika") is a label, not English prose.
        accented_words = sum(word is not None and _marked(word) for word in found)
        if longest >= 4 and accented_words <= longest and not all(word[0].isupper() for word in foreign):
            return False
    return True


def is_vietnamese_prose(text):
    """Check conversational prose with exceptions for names, terminology and references."""
    text = unicodedata.normalize('NFC', text)
    text = _PERCENTILE.sub(_blank, _without_notation(text))
    text = re.sub(r'(?<=\d)[ \t]*(?:ms|s|[kMGm]?W(?:h)?|[kMm]?V|[km]?A|[kMG]?Hz|°[CF])\b', _blank, text)
    text = _COLUMN.sub(_blank, DOCUMENT_CODE.sub(_blank, text))
    text = re.sub(r'\b(nhánh|branch)\s+(?:main|develop)\b', r'\1', text, flags=re.I)
    text = _REFERENCE.sub(_blank, text)
    text = _LABEL.sub(_blank, text)
    text = _TERM.sub(_blank, text)
    original = list(_TOKEN.finditer(text))
    if any(not all('LATIN' in unicodedata.name(c, '') for c in token.group()) for token in original):
        return False
    if _ENGLISH_PHRASE.search(text):
        return False
    residual = _names(text)
    for match in _TOKEN.finditer(residual):
        word = match.group()
        if vietnamese_word(word):
            continue
        # Product identifiers such as AcmeCloud are names; normal title-cased words are not.
        if re.fullmatch(r'[A-Z][a-z]+(?:[A-Z][a-z0-9]+)+', word) and word.casefold() not in _PROSE:
            continue
        return False
    return True
