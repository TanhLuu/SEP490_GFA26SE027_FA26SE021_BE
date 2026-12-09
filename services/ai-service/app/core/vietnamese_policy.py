"""Bounded Vietnamese-only prose policy, with explicit terminology and name exceptions.

No model call decides whether its own output is permitted. A capital letter or
quotation marks alone never exempt an English sentence. Unknown foreign terms
must be added deliberately to TERMS rather than accepted as arbitrary prose.
"""
import re
import unicodedata

TERMS = (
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
    'GitHub', 'GitLab', 'Android', 'iOS', 'Flutter', 'Dart', 'Python', 'JavaScript',
    'TypeScript', 'React', '.NET', 'EF Core', 'MediatR', 'PostgreSQL', 'Redis',
    'RabbitMQ', 'Docker', 'Traefik', 'Cloudflare', 'Tailscale', 'FCM',
    'VCCI', 'BNI', 'SME', 'SMEs', 'HUBA', 'FPT', 'TP', 'HCM', 'TNHH', 'CTCP',
    'NĐ', 'CP', 'QĐ', 'TT', 'BTC', 'UBND', 'HĐQT', 'ISO', 'IEC', 'WTO',
    'ASEAN', 'EU', 'US', 'UK', 'UN', 'ID', 'CO', 'CQ',
    'v.v.', 'v/v', 'ThS', 'TS', 'PGS', 'GS', 'ĐH', 'DN', 'DNNVV', 'CNTT',
    'TMĐT', 'SXKD', 'HĐND', 'NQ', 'VPCP', 'BKHĐT', 'BCT', 'XNK', 'HTX',
    'BCH', 'CLB', 'ĐKKD', 'GPKD', 'MST', 'ĐKDN', 'ĐVT', 'STT', 'CCCD',
    'VND', 'VNĐ', 'USD', 'EUR', 'kg', 'km', 'mm', 'cm', 'ha',
)
_TERM = re.compile(r'(?<![\w])(?:' + '|'.join(re.escape(term) for term in sorted(TERMS, key=len, reverse=True)) + r')(?![\w])', re.I)
_TOKEN = re.compile(r'[^\W\d_]+', re.UNICODE)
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
    r'ông|bà|anh|chị|tác giả|người phụ trách|họ tên|họ và tên|tên riêng|tên doanh nghiệp)\s*[:：]?\s*["“]?$', re.I)
_ENGLISH_PHRASE = re.compile(r'\b(?:i am|i can|i go|i will|i have|i need|can i|can you|he is|he can|she is|it is|it can|we are|we can|you are|you can|they are|they can|this is|there is|there are|do not|good morning)\b', re.I)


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
            if end > index and not re.fullmatch(r'[ \t\-]+', text[tokens[end-1].end():token.start()]):
                break
            if not word[0].isupper() or word.casefold() in _PROSE:
                break
            end += 1
        if end > index:
            preceded = bool(_NAME_HEAD.search(text[max(0, first.start()-80):first.start()]))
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


def is_vietnamese_prose(text):
    """Check conversational prose with exceptions for names, terminology and references."""
    text = unicodedata.normalize('NFC', text)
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
