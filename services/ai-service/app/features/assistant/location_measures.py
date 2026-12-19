"""Answer explicit location-based duration comparisons from unambiguous source clauses."""
import asyncio
import re
from dataclasses import dataclass

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.assistant_grounding import body
from app.features.assistant.policy_evidence import has_private_fields
from app.features.execution.embeddings import cosine, create_embedding_service

_UNITS = {
    'phút': 'phút minute minutes minuto minutos minuten',
    'giờ': 'giờ hour hours heure heures horas hora stunden',
    'ngày': 'ngày day days jour jours día días tage tagen',
    'tuần': 'tuần week weeks semaine semaines semana semanas wochen',
    'tháng': 'tháng month months mois mes meses monate monaten',
    'năm': 'năm year years an ans año años jahre jahren',
}
_UNIT = {word: unit for unit, words in _UNITS.items() for word in words.split()}
_DURATION = re.compile(r'(?<![\w.,+–/-])(\d{1,6})\s+(' + '|'.join(_UNIT) + r')\b', re.I)
_LABEL = re.compile(r'(thời gian|thời hạn|chu kỳ|thời lượng|kỳ hạn) [\w -]{2,75}', re.I)
_BUDGET = re.compile(r'\b(?:ngân sách|kinh phí|dự toán)\b', re.I)
_FINANCIAL = re.compile(r'\b(?:ngân sách|kinh phí|dự toán|chi phí|chi tiêu|budget\w*|presupuesto|haushalt\w*|'
                        r'vnd|vnđ|usd|eur|dollars?|euros?|triệu|tỷ)\b|\d\s*đồng\b|[€$₫]', re.I)


def budget_question(text):
    return bool(_BUDGET.search(text) and re.search(r'bao nhiêu|mấy tiền', text, re.I))


def missing_budget(hits, text):
    return budget_question(text) and not any(_FINANCIAL.search(body(h.content)) for h in hits)


def comparison(text):
    match = re.fullmatch(r'(?:hãy )?so sánh (.+?)[.?!]?(?:\s+nêu (?:từng mức|rõ)(?: và đơn vị)?(?: theo tài liệu)?[.!]?)?', text.strip(), re.I)
    if not match:
        return ()
    pairs = []
    for part in re.split(r'\s+(?:và|với|so với)\s+', match[1], flags=re.I):
        pair = re.fullmatch(r'(.+?)\s+(?:tại|ở)\s+([\w -]{1,60})', part, re.I)
        if not pair or not _LABEL.fullmatch(pair[1]) or not pair[2][0].isupper():
            return ()
        pairs.append(pair.groups())
    return tuple(pairs) if 2 <= len(pairs) <= 4 else ()


@dataclass(frozen=True)
class Measure:
    hit: object
    quote: str
    phrase: str
    value: str


def measures(hits, site):
    location = re.compile(r'^(?:tại|ở|in|at|à|en)\s+' + re.escape(site) + r'(?:,\s+|\s+wird\s+|\s+)', re.I)
    for hit in hits:
        for line in body(hit.content).splitlines():
            if len(line) > 700 or not location.match(line) or has_private_fields(line):
                continue
            # Never flatten ranges, exceptions or multiple amounts into one value.
            clause = re.split(r'(?<=[.!?])\s+', line, 1)[0]
            if len(re.findall(r'\d+', clause)) != 1 or re.search(
                    r'\b(?:không|ít nhất|tối đa|nếu|trừ|not|unless|minimum|maximum|up to|at least|'
                    r'nein|nicht|kein|no|pas|hasta|moins|mindestens|bisher|formerly)\b|[<>@]', clause, re.I):
                continue
            amount = _DURATION.search(clause)
            if amount:
                phrase = location.sub('', re.sub(r'\d+', '', clause)).rstrip('.!?')
                yield Measure(hit, clause, phrase, amount[1] + ' ' + _UNIT[amount[2].casefold()])


async def _vectors(database, settings, tenant, hits, phrases):
    """One short batching window per authorized scope. Never share answers or retain vectors."""
    scope = (tenant, frozenset((h.document_id, h.source_version, h.content_sha256) for h in hits))
    pending = database.pending_measure_batches
    batch = pending.get(scope)
    if batch is not None:
        terms, signal = batch
        if isinstance(terms, frozenset):
            if terms.issuperset(phrases):
                return await asyncio.shield(signal)
        elif len(terms.union(phrases)) <= 32:
            terms.update(phrases)
            return await asyncio.shield(signal)
    terms = set(phrases)
    signal = asyncio.get_running_loop().create_future()
    pending[scope] = (terms, signal)
    try:
        await asyncio.sleep(.15)
        if pending.get(scope, (None, None))[1] is signal:
            pending[scope] = (frozenset(terms), signal)
        texts = sorted(terms)
        service = create_embedding_service(database, settings)
        _, vectors = await service.embed_with_model(tenant, texts)
        indexed = dict(zip(texts, vectors, strict=True))
        signal.set_result(indexed)
        return indexed
    except asyncio.CancelledError:
        signal.set_exception(ExecutionError(ErrorCode.BUSY))
        signal.exception()
        raise
    except Exception as exc:
        signal.set_exception(exc)
        signal.exception()
        raise
    finally:
        if pending.get(scope, (None, None))[1] is signal:
            del pending[scope]


async def resolve(grounded, tenant, hits, pairs):
    # Rank the metric independently of location and numeric distractors.
    pools = [list(measures(hits, site)) for _, site in pairs]
    phrases = list(dict.fromkeys([label for label, _ in pairs] + [m.phrase for pool in pools for m in pool]))
    if any(not pool for pool in pools) or len(phrases) > 32:
        return ()
    indexed = await _vectors(grounded.execution.database, grounded.settings, tenant, hits, phrases)
    result = []
    for (label, site), pool in zip(pairs, pools):
        ranked = sorted(((cosine(indexed[label], indexed[m.phrase]), m) for m in pool),
                        key=lambda item: -item[0])
        score, best = ranked[0]
        # A lone candidate has no runner-up to disambiguate a near miss.
        if score < (.68 if len(pool) == 1 else .57) or any(score - other < .05 and m.quote != best.quote for other, m in ranked[1:]):
            raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
        result.append((f'{label[0].upper()}{label[1:]} tại {site}: {best.value}.', best))
    return result
