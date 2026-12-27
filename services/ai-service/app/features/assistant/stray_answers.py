"""An answer that is not what its own source says: "3 mét" above "at least 1.5 metres", or somebody named for what nobody is said to do.

Checked after the model has read, by what it cites itself. Nothing is asked of a model here; what the sentence says is shown instead.
"""
import re

from app.core.errors import ErrorCode, ExecutionError
from app.core.vietnamese_policy import fold
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.grounded_reader import _compared, other_documents
from app.features.assistant.section_translation import _figures
from app.features.assistant.table_answers import _DUTIES, duties_alike
from app.features.assistant.translated_topics import _parts, _quoted
from app.features.assistant.unfounded_answers import _SOMEONE, _plain
from app.features.execution.embeddings import cosine
from app.features.execution.output_validation import evidence_numbers

_SENTENCE = re.compile(r'(?<=[.!?;])\s+(?=\S)')
_HOW_MUCH = re.compile(r'(?<!\w)(?:bao nhiêu|mấy|bao lâu|bao xa)(?!\w)', re.I)
_WHO = re.compile(r'(?:theo tài liệu,? |vậy |thế |còn |cho (?:tôi|mình|em) hỏi )?(?:ai|người nào|những ai) (?!là |tên )(?:sẽ |đã |được |phải |có thể |chịu trách nhiệm |phụ trách )*\w', re.I)
_COUNTED = {word: str(value) for value, word in enumerate('một hai ba bốn năm sáu bảy tám chín mười'.split(), 1)}
_PER = r'(?:một|mỗi|1|từng)'
# Somebody in an English sentence: a word for people or for an organisation, "by" somebody, or a name.
_THINGS = (r'(?!(?:water|river|paper|number|letter|weather|winter|summer|autumn|computer|printer|container|server|power|tower|shower|corner|border|layer|filter|meter|metre|litre|centre|center|theatre|order|folder|cover|cooler|heater|boiler|freezer|'
           r'chapter|poster|banner|counter|register|master|matter|dinner|butter|sugar|september|october|november|december|quarter|semester|under|over|after|before|other|another|whether|however|never|ever|per|either|neither|rather|together|'
           r'further|later|earlier|better|larger|smaller|higher|lower|longer|shorter|faster|slower|cleaner|newer|older|greater|fewer|upper|inner|outer|former|proper|floor|door|motor|sensor|error|colou?r|flavou?r|harbou?r|factor|monitor|mirror|'
           r'indoor|outdoor|major|minor|prior|for|or|nor|list|exist|consist|assist|first|test|rest|west|east|cost|post|must|just|least|most|past|plant|restaurant|important|constant|relevant|significant|grant|want|instant|distant|'
           r'fee|coffee|free|three|see|tree|degree|agree|guarantee|refer|offer|enter|deliver|consider|transfer|differ|answer|remember|discover|recover|gather)s?\b)')
_SOMEBODY = re.compile(r"\b(?:[Tt]eams?|[Ss]taff|[Mm]embers?|(?i:" + _THINGS + r")\w+(?:man|men|woman|women|ager|ector|icer|or|ers?|ist|ists|ants?|ees?)|[Tt]own|[Cc]ity|[Cc]ompan(?:y|ies)|[Cc]ouncil|[Cc]ommittee|[Bb]oard|[Pp]eople|[Pp]ersons?|[Cc]lubs?"
                       r"|[Aa]ssociations?|[Gg]roups?|[Oo]ffices?|[Dd]epartments?|who|[Hh]e|[Ss]he|[Tt]hey|[Ww]e|I|[Yy]ou|[Aa]nyone|[Ee]veryone|[Nn]obody|[Ff]amil(?:y|ies)|[Pp]arents?|[Cc]hild(?:ren)?|[Ss]tudents?|[Aa]dults?|[Gg]uests?"
                       r"|[Cc]lients?|[Pp]ilots?|[Cc]hiefs?|[Hh]eads?|[Cc]lerks?|[Nn]urses?|[Bb]anks?|[Ss]chools?|[Hh]ospitals?|[A-Z]{2,4})\b|\bby (?:the |an? )?[A-Za-z]|(?<=[a-z,;:] )[A-Z][a-z]+ [A-Z][a-z]+")
_DOING = re.compile(r'(?:theo tài liệu,? |vậy |thế |còn |cho (?:tôi|mình|em) hỏi )?(?:những )?(?:ai|người nào) (?:là người |sẽ |đã |đang |được |phải |có thể |chịu trách nhiệm |có trách nhiệm |có quyền |phụ trách |đảm nhận |thực hiện )*(?P<work>.+?)(?: (?:vậy|thế|ạ|nhỉ))*[?!. ]*', re.I)
_IDLE = frozenset('ai la gi co duoc phai se da cho cua trong o va hoac cac nhung nguoi nao viec lam phan the dang lo theo tai lieu nay voi ve cong the an of to in on for and or with by is are be who does do this that at from'.split())
_OTHER_WORK = .5  # Below it what is cited is some other work: "tưới nước" and "lập kế hoạch gieo trồng" are .43 alike.
_CLEARLY, _ABOUT_IT = .08, .44  # How much nearer another sentence is to the question, and how near it must be to be shown.


def _spelled_figures(text):
    return _figures(text) | {_COUNTED[word] for word in re.findall(r'\w+', text.casefold()) if word in _COUNTED}


def _sentences(text):
    return [sentence.strip() for line in text.splitlines() for sentence in ([line] if ' | ' in line else _SENTENCE.split(line)) if sentence.strip()]


def _shown(hits, sentence, quote, lead=''):
    """The sentence of the source below its heading, in the form of the other answers the server writes."""
    parts = [part for part in _parts(hits) if sentence in part.text.value and any(one is quote.hit for one in part.section.hits)]
    place = min(parts, key=lambda part: len(part.text.value), default=None)
    return lead + (f'Tài liệu viết ở “{_quoted(place.section.label)}”:\n' if place else 'Tài liệu viết như sau:\n') + sentence


async def _nearest(grounded, command, question, sentences):
    vectors = await _compared(grounded, command, [question, *sentences]) if sentences else None
    return [cosine(vectors[0], vector) for vector in vectors[1:]] if vectors else None


async def corrected(grounded, command, question, hits, found):
    """(sections, quotes, …) with the text put right, the same object when nothing speaks against the answer."""
    sections, quotes, passages, calls, usage = found
    if len(sections) != 1 or not quotes:
        return found
    text = sections[0]['text']
    if _HOW_MUCH.search(question) and 'cách tính' not in text and (sentence := await _misread(grounded, command, question, text, quotes) or _per_other(question, text, quotes)):
        kept = next(quote for quote in quotes if sentence in quote.quote)
        return _replaced(found, _shown(hits, sentence, kept), EvidenceQuote(kept.hit, sentence))
    if _WHO.match(question.strip()):
        if nearer := await _nobody(grounded, command, question, hits, quotes):
            hit, sentence = nearer
            return _replaced(found, _shown(hits, sentence, EvidenceQuote(hit, sentence), 'Tài liệu không ghi rõ ai làm việc này.\n'), EvidenceQuote(hit, sentence))
        if await _other_work(grounded, command, question, hits, quotes):
            raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
        if own := await _own_contact(grounded, command, question, text, hits, quotes):
            return _replaced(found, _shown(hits, own.quote, own), own)
    return found


def _replaced(found, text, quote):
    sections, _, passages, calls, usage = found
    return [{**sections[0], 'text': text, 'sources': [1]}], [quote], passages, calls, usage


async def _misread(grounded, command, question, text, quotes):
    """"Lối đi phải rộng 3 mét" cites "at least 1.5 metres wide": the figure is that of another sentence. The sentence that is cited, '' when all is well."""
    asked = _spelled_figures(question)
    told, proven = evidence_numbers(text) - asked, set().union(*(_spelled_figures(quote.quote) for quote in quotes))
    if not told or told & proven or not proven - asked:
        return ''
    sentences = [sentence for quote in quotes for sentence in _sentences(quote.quote) if evidence_numbers(sentence) - asked]
    if len(sentences) > 1:
        scores = await _nearest(grounded, command, question, sentences)
        return sentences[max(range(len(sentences)), key=scores.__getitem__)] if scores else ''
    return sentences[0] if sentences else ''


def _per_other(question, text, quotes):
    """"Một đợt được bao nhiêu" of "4.500.000 đồng một năm học, phát làm 2 đợt": the amount is for the year, so the sentence speaks for itself."""
    asked = re.search(rf'(?<!\w){_PER} (?P<unit>\w+)(?= .*(?<!\w)bao nhiêu)|(?<!\w)bao nhiêu(?: \w+){{0,3}} {_PER} (?P<behind>\w+)', question.casefold())
    unit = asked and (asked['unit'] or asked['behind'])
    if not unit or len(quotes) != 1:
        return ''
    for sentence in _sentences(quotes[0].quote):
        given = re.search(rf'\d[\d.,]*(?: [^\W\d_]+){{1,3}}? {_PER} (?P<unit>\w+)', sentence.casefold())
        if given and given['unit'] != unit and re.search(rf'\d+ {re.escape(unit)}(?!\w)', sentence.casefold()) and evidence_numbers(text) & evidence_numbers(given[0]):
            return sentence
    return ''


async def _nobody(grounded, command, question, hits, quotes):
    """(hit, sentence) that tells of what is asked and names nobody, when what is cited is about something else. "Ai lấy mẫu nước": "Water was taken at 6 sites"."""
    foreign = other_documents(hits)
    own = [hit for hit in hits if hit.document_id == quotes[0].hit.document_id]
    if quotes[0].hit.external_document_id not in foreign:
        # "Kiểm tra niêm phong của xe" cited for "ai kiểm tra niêm phong", with nobody in the sentence, the one before it or its heading.
        cited = [sentence for quote in quotes for sentence in _sentences(quote.quote)]
        around = ' '.join((_before(quotes[0]), *cited))
        if len(cited) == 1 and ' | ' not in cited[0] and not _SOMEONE.search(_plain(around)) and not re.search(r'(?<=[^\W\d_] )[A-ZĐÀ-Ỹ][^\W\d_]+ [A-ZĐÀ-Ỹ]|\b[A-Z]{2,4}\b(?!-?\d)', cited[0]):
            work = _DOING.fullmatch(question.strip())
            if work and not _telling(work['work']) <= _telling(cited[0]) and f" {' '.join(fold(work['work']).split()[:2])} " not in f' {fold(cited[0])} ':
                raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)  # "Cầu cần thiết và khả thi" for "ai thiết kế cầu".
            return quotes[0].hit, cited[0]
        return None
    lines = {sentence: hit for hit in own for sentence in _sentences(hit.content.partition('\n')[2]) if ' | ' not in sentence and len(sentence.split()) > 3}
    cited = [sentence for quote in quotes for sentence in _sentences(quote.quote)]
    if not lines or len(lines) > 400:
        return None
    scores = await _nearest(grounded, command, question, [*lines, *cited])
    if not scores:
        return None
    best = max(range(len(lines)), key=scores.__getitem__)
    sentence = [*lines][best]
    if scores[best] < _ABOUT_IT or scores[best] - max(scores[len(lines):]) < _CLEARLY or _SOMEBODY.search(sentence):
        return None
    return lines[sentence], sentence


async def _other_work(grounded, command, question, hits, quotes):
    """"Ai tưới nước cho ruộng" cites who plans the sowing: not one word of what is asked, and another meaning."""
    match = _DOING.fullmatch(question.strip())
    if not match or len(match['work'].split()) > 8:
        return False
    work, foreign = match['work'], quotes[0].hit.external_document_id in other_documents(hits)
    cited = [piece for quote in quotes for sentence in _sentences(quote.quote) for piece in ([cell.partition(': ')[2] or cell for cell in sentence.split(' | ')] if ' | ' in sentence else [sentence]) if re.search(r'[^\W\d_]{2}', piece)]
    if not cited or not foreign and _telling(work) & _telling(' '.join((*cited, *map(_before, quotes)))):
        return False
    if not foreign:
        scores = await _nearest(grounded, command, work, cited)
        return bool(scores) and max(scores) < _OTHER_WORK
    if any(' | ' in quote.quote and not re.search(r'(?:^|\| )[^|:]*(?:'+_DUTIES.pattern+r'|\b(?:role|position|job|chuc vu|vai tro|chuc danh)\b)[^|:]*: ', _plain(quote.quote)) for quote in quotes):
        return False  # "Cabinet: B | Content: acids | Key: Lucas" is no list of duties.
    cited = [label[1] if (label := re.fullmatch(r"([^:|]{2,40}): (?:[A-ZĐÀ-Ỹ][\w.'’-]* ?){2,5}[.;]?", piece)) else piece for piece in cited]  # "Claims manager: Ingrid Falk."
    # A name is no duty, and "Night manager" is somewhat like anything: two words must say more than a sentence.
    cited = [piece for piece in cited if len(piece.split()) < 2 or not all(word[:1].isupper() for word in piece.split())]
    scores = await duties_alike(grounded, command, work, cited)
    return bool(scores) and all(score < _OTHER_WORK + (.02 if len(piece.split()) > 2 else .08) for piece, score in zip(cited, scores))


async def _own_contact(grounded, command, question, text, hits, quotes):
    """The line of the one asked for, when "Claims manager: Ingrid Falk. Spare parts: Tomas Reyes." was answered with the other name."""
    match = _DOING.fullmatch(question.strip())
    lines = {label[0].strip(): (label[1].strip(), label[2].strip(), quote.hit) for quote in quotes if ' | ' not in quote.quote for label in re.finditer(r"([^:.;|\n]{2,40}): ((?:[A-Z][\w'’-]+(?: |(?=[.;,\n]|$))){2,4})[.;]?", quote.quote)}
    if not match or len(lines) < 2 or sum(name in text for _, name, _ in lines.values()) != 1 or quotes[0].hit.external_document_id not in other_documents(hits):
        return None
    scores = await duties_alike(grounded, command, match['work'], [label for label, _, _ in lines.values()])
    if not scores or (ranked := sorted(scores, reverse=True))[0] < _OTHER_WORK + .08 or ranked[0] - ranked[1] < .1:
        return None
    line = [*lines][scores.index(ranked[0])]
    return EvidenceQuote(lines[line][2], line) if lines[line][1] not in text else None


def _telling(text):
    return {re.sub(r'(?<=[a-z]{3})(?:ing|ed|es|s|er|or|ion|ment)$', '', word) for word in re.findall(r'[^\W_]+', fold(text))} - _IDLE


def _before(quote):
    from app.features.assistant.numbered_sections import _path
    start = max(quote.hit.content.find(quote.quote), 0)
    return ' '.join((*_path(quote.hit)[1:], quote.hit.content[max(0, start - 160):start]))


_BEST = re.compile(r'(?<!\w)(?:giỏi|tốt|đẹp|hay|ngon|uy tín|quan trọng|nguy hiểm|hiệu quả|phù hợp|nổi tiếng|khó|dễ|chăm chỉ|xuất sắc|đáng tin|vui|sạch|an toàn|thân thiện|được yêu thích|được ưa chuộng|được ưa thích) nhất(?!\w)', re.I)
_RANKED = re.compile(r'(?<!\w)(?:nhất|hàng đầu|đứng đầu|số một|quan trọng|ưu tiên|xuất sắc|giỏi|tốt|key|critical|most|best|top|worst|priority|essential|(?!(?:test|rest|west|latest|interest|request|guest|invest|harvest|forest|honest|contest|protest|suggest|digest)\b)[a-z]{3,}est)(?!\w)', re.I)


def unranked(question, hits):
    """"Bác sĩ nào giỏi nhất" of a document that ranks nobody: what it counts is no judgement."""
    return bool(_BEST.search(question)) and not any(_RANKED.search(line) for hit in hits for line in hit.content.splitlines()[1:])


def check_ranked(question, hits):
    if unranked(question, hits):
        raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
