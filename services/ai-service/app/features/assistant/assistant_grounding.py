"""Evidence selection for association answers; no extra model call or invented facts.

Ranking is a relevance aid, never an authorization check. Callers must supply only
the chunks already selected by the tenant/document access filters.
"""
from contextvars import ContextVar
from functools import lru_cache, wraps
import math
import re
import unicodedata
from collections import Counter

from app.core.vietnamese_policy import DOCUMENT_CODE


ANSWER_REVISION = "document-only-rag-20261225-v134"
_FILLER = frozenset((
    "toi ban cho hay la cua ve va co khong bao nhieu khi nao theo trong duoc de cac nhung mot nay do thi ra sao "
    "giup can moi nam mau luc may the tu den nhu gi biet xin vui long noi dung thong tin cu the"
).split())


_tokens = ContextVar("document_tokens", default=None)


def reuse_document_tokens(read):
    """Bound reuse to one authorized read, including concurrent requests and cancellation."""
    @wraps(read)
    async def scoped(*args, **kwargs):
        cache = lru_cache(maxsize=512)(_words)
        token = _tokens.set(cache)
        try:
            return await read(*args, **kwargs)
        finally:
            _tokens.reset(token)
            cache.cache_clear()
    return scoped


def words(text):
    return (_tokens.get() or _words)(text)


def _words(text):
    value = unicodedata.normalize("NFD", text.casefold()).replace("đ", "d")
    value = "".join(char for char in value if unicodedata.category(char) != "Mn")
    return tuple(re.findall(r"[^\W_]+", value))


def body(text):
    # A structured chunk's title/path is metadata, not a factual sentence.
    return re.sub(r"^\[[^\n]*\]\s*\n", "", text).strip()


def _features(text):
    # Match the accented monetary noun, never "gia" in "gia hạn" or a name.
    tokens = words(re.sub(r"\bgiá\b", "phí", text, flags=re.I))
    return {word for word in tokens if word not in _FILLER and not re.fullmatch(r"(?:19|20)\d{2}", word)}, set(zip(tokens, tokens[1:]))


def rank_passages(hits, query, limit):
    """Rerank the entire fused pool before top-k, emphasizing exact phrases in body.

    This keeps an article matching a specific condition ahead of documents whose
    repeated titles alone contain the question's terms. Incoming ranks retain weight for
    cross-language paraphrases; content and its hash are never rewritten.
    """
    if not hits:
        return ()
    # References to the container are not the subject being looked up. Keeping
    # "tài liệu" in a question about a name/method makes generic deliverables
    # outrank the actual field in a report. This affects relevance, never scope.
    focused_query = re.sub(r'\btài\s+liệu\b', ' ', query, flags=re.I)
    wanted, phrases = _features(focused_query)
    if not wanted:
        return tuple(hits[:limit])
    contents = [body(hit.content) for hit in hits]
    features = [_features(content) for content in contents]
    counts = Counter(word for present, _ in features for word in present)
    weights = {word: 1 + math.log((len(hits) + 1) / (counts[word] + 1)) for word in wanted}
    total = sum(weights.values())
    useful_phrases = {pair for pair in phrases if all(word not in _FILLER for word in pair)}
    years = set(re.findall(r"\b(?:19|20)\d{2}\b", query))
    identifiers = set(DOCUMENT_CODE.findall(query.upper()))

    def score(index):
        present, pairs = features[index]
        coverage = sum(weight for word, weight in weights.items() if word in present) / total
        exact = len(useful_phrases & pairs) / max(1, len(useful_phrases))
        # A period not present in this chunk must not outrank an exact period match.
        period = .3 if years and years <= set(re.findall(r"\b(?:19|20)\d{2}\b", hits[index].content)) else 0
        # The last structural heading describes this article's purpose. Keep
        # the repeated document title out, but do not discard headings such as
        # "Điều kiện tham gia" merely because its body does not repeat them.
        heading = hits[index].content.split('\n',1)[0]
        section = heading.rsplit('›',1)[-1].rstrip(']') if '›' in heading else ''
        _,section_pairs=_features(section)
        section_pairs={pair for pair in section_pairs if all(word not in _FILLER and not word.isdigit() for word in pair)}
        section_match=len(useful_phrases & section_pairs)/max(1,len(section_pairs))
        # Short inline field/section labels are useful even when an extractor
        # left them inside a large section (e.g. "Tác giả:", "Mục đích:").
        # Incidental words deep in prose should not outrank the requested field.
        lines = contents[index].splitlines()
        labels=[line.split(':',1)[0] for line in lines
                if ':' in line and 1<=len(line.split(':',1)[0].split())<=12]
        field_match = max((sum(weights.get(word, 0) for word in _features(label)[0]) / total
                           for label in labels), default=0)
        # Extracted tables keep cells on separate lines. Their concise labels
        # should not lose to long prose merely because the latter repeats more
        # generic query words. Latin prefixes mirror the English lexical hint.
        cells=set()
        for line in lines:
            tokens=words(line)
            if 1<=len(tokens)<=3:cells.update(tokens)
        cell_match=sum(weight for word,weight in weights.items() if len(word)>=4 and word.isalpha()
            and any(cell==word or (word.isascii() and cell.startswith(word)) for cell in cells))/total
        # Keep the incoming retrieval prior when translated terms barely overlap.
        # A complete lexical match, exact identifier or date still takes priority.
        prior = .85 / (index + 1) if len(wanted) >= 3 else 0
        return prior + coverage + .6 * exact + period + 2 * section_match + 1.5 * field_match + 2 * cell_match

    def basis(index):
        # An explicit requested basis precedes mere lexical similarity:
        # "12 tháng" cannot substitute for "theo tháng".
        return any(re.search(rf"(?:theo|mỗi|hàng)\s+{unit}\b|/\s*{unit}\b", query, re.I)
            and re.search(rf"(?:theo|mỗi|hàng)\s+{unit}\b|/\s*{unit}\b", body(hits[index].content), re.I)
            for unit in ("ngày", "tuần", "tháng", "năm"))

    def period_matches(index):
        return not years or years <= set(re.findall(r"\b(?:19|20)\d{2}\b", (hits[index].title or "") + hits[index].content))

    def identifier_matches(index):
        if not identifiers:
            return 0
        codes = DOCUMENT_CODE.findall(body(hits[index].content).upper())
        return len(identifiers.intersection(codes))

    ordered = sorted(range(len(hits)), key=lambda index: (
        -identifier_matches(index), -period_matches(index), -basis(index), -score(index), index))
    return tuple(hits[index] for index in ordered[:limit])
