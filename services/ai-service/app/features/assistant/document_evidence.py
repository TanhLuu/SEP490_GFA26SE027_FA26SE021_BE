"""Verbatim evidence selection and paragraph-to-source mapping for document workflows."""
from dataclasses import dataclass, replace
import json
import re

from app.core.errors import ErrorCode, ExecutionError
from app.core.vietnamese_policy import DOCUMENT_CODE, equations, mostly_vietnamese
from app.features.assistant.assistant_grounding import body, words
from app.features.assistant.assistant_answer_language import validate_preferred_language
from app.features.execution.output_validation import (
    AssistantOutputValidator, EvidenceBoundOutputValidator, strict_object, reject_output)
from app.features.execution.schemas import ContextCitation


def quote_selection_schema(source_count, *, source_only=False):
    properties = {'source': {'type': 'integer', 'minimum': 1, 'maximum': source_count}}
    if not source_only:
        properties['quote'] = {'type': 'string', 'minLength': 24, 'maxLength': 1200}
    return {'type': 'object', 'properties': {'passages': {'type': 'array', 'maxItems': 2,
        'items': {'type': 'object', 'properties': properties, 'required': list(properties),
                  'additionalProperties': False}}},
        'required': ['passages'], 'additionalProperties': False}


def json_object(value):
    value = value.strip()
    if value.startswith('```json\n') and value.endswith('\n```'):
        value = value[8:-4]
    try:
        result = json.loads(value, object_pairs_hook=strict_object)
        if not isinstance(result, dict):
            raise ValueError
        return result
    except (ValueError, TypeError):
        reject_output(ErrorCode.ASSISTANT_INVALID_RESPONSE,'DOCUMENT_JSON_OBJECT')


def source_quote(quote, source):
    if not isinstance(quote, str) or not 24 <= len(quote.strip()) <= 1200:
        raise ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE)
    # Accept whitespace normalization, but return the original source slice.
    pattern = r'\s+'.join(re.escape(word) for word in quote.split())
    match = re.search(pattern, source)
    if match is None:
        # Small models sometimes insert a space inside a date or amount. Ignore
        # whitespace only, then return the exact original slice. No characters,
        # punctuation, signs, digits or capitalization may be changed.
        positions=[index for index,char in enumerate(source) if not char.isspace()]
        compact=''.join(source[index] for index in positions)
        needle=''.join(char for char in quote if not char.isspace())
        start=compact.find(needle)
        if start<0:raise ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE)
        return source[positions[start]:positions[start+len(needle)-1]+1]
    return match.group()


@dataclass(frozen=True)
class EvidenceQuote:
    hit: object
    quote: str

    def review_source(self, index):
        """Section names are context only. Omit the file name and keep proof separate."""
        source = {'source': index, 'quote': body(self.quote)}
        header, newline, _ = (getattr(self.hit, 'content', '') or '').partition('\n')
        if newline and header.startswith('[') and header.endswith(']') and '›' in header and len(header) <= 200:
            source['section'] = header[:-1].split('›', 1)[1].strip()
        return source


_SECTION_CHARS = 120
_JOINED_CHARS = 700
_MAX_SUPPORTS = 8  # Of one source; the back end refuses more.


def cited_excerpt(quote):
    """The quoted lines under the name of the section they stand in, so that a reader can find them in the document."""
    header, newline, _ = quote.hit.content.partition('\n')
    title = ' '.join((getattr(quote.hit, 'title', None) or '').split())
    if not newline or not (header.startswith('[') and header.endswith(']')):
        return quote.quote
    path = header[1:-1].split(' › ')
    if title and path[0] and title.startswith(path[0]):
        path = path[1:]
    section = ' › '.join(path[-2:])
    if not path or not section or len(section) > _SECTION_CHARS or ' | ' in section or '\n' in section or path[-1] in quote.quote.split('\n', 1)[0]:
        return quote.quote
    return f'Mục “{section}”:\n{quote.quote}'


def _joined(cited):
    """[(quote, supports)]: lines that follow each other are shown as one, a line inside another only once."""
    found = []
    for quote, supports in cited:
        same = [i for i, (other, _) in enumerate(found) if other.hit.external_document_id == quote.hit.external_document_id]
        for i in same:
            other, told = found[i]
            both = tuple(dict.fromkeys((*told, *supports)))
            if len(both) > _MAX_SUPPORTS:
                continue
            if quote.quote in other.quote or other.quote in quote.quote:
                found[i] = max(other, quote, key=lambda one: len(one.quote)), both
                break
            start = other.hit.content.find(other.quote)
            after = start + len(other.quote)
            gap = other.hit.content.find(quote.quote, after) if other.hit.chunk_id == quote.hit.chunk_id and told == supports else -1
            whole = other.hit.content[start:gap + len(quote.quote)] if start >= 0 and gap >= 0 else ''
            if whole and not other.hit.content[after:gap].strip() and len(whole) <= _JOINED_CHARS:
                found[i] = EvidenceQuote(other.hit, whole), told
                break
        else:
            found.append((quote, supports))
    return found


def without_section(excerpt):
    """The exact text of the document again."""
    return re.sub(r'\AMục “[^\n]*”:\n', '', excerpt)


@dataclass(frozen=True)
class QuoteSelectionValidator:
    passages: tuple
    source_only: bool = False
    failure_code = ErrorCode.ASSISTANT_INVALID_RESPONSE

    @property
    def repair_instruction(self):
        if self.source_only:
            return 'Return only JSON {"passages":[{"source":1}]} with supplied source numbers.'
        return 'Return only JSON {"passages":[{"source":1,"quote":"exact source text"}]}; use only supplied sources.'

    def validate(self, value):
        data = json_object(value)
        rows = data.get('passages')
        if set(data) != {'passages'} or not isinstance(rows, list) or len(rows) > 2:
            reject_output(self.failure_code,'DOCUMENT_JSON_SHAPE')
        fields = {'source'} if self.source_only else {'source', 'quote'}
        result = []
        for row in rows:
            if (not isinstance(row, dict) or set(row) != fields
                    or type(row['source']) is not int or not 1 <= row['source'] <= len(self.passages)):
                reject_output(self.failure_code,'DOCUMENT_SECTION_OR_QUOTE')
            text = self.passages[row['source']-1].text
            quote = text if self.source_only else source_quote(row['quote'], text)
            result.append(dict(source=row['source'], quote=quote))
        return json.dumps({'passages': result}, ensure_ascii=False)


_COUNT_UNITS = {
    'second': 'giây', 'page': 'trang', 'document': 'tài liệu', 'file': 'tệp', 'day': 'ngày',
    'week': 'tuần', 'month': 'tháng', 'year': 'năm', 'hour': 'giờ', 'minute': 'phút',
}


_RECORD_MEASURE = re.compile(
    r'([+-]?\d+(?:[.,]\d+)*)(?:\s*(%|(?:°[cf]|kg|mg|g|km|cm|mm|m|ml|l|'
    + '|'.join(_COUNT_UNITS.values()) + r')\b))?'
)


def same_record_measurements(source, translation):
    """A complete record must preserve both numeric identifiers and their units."""
    def values(text):
        normalized = translated_units(" ".join(text.casefold().split()))
        return _RECORD_MEASURE.findall(normalized.replace("−", "-"))
    return values(source) == values(translation)


_WEEKDAYS = ('monday', 'tuesday', 'wednesday', 'thursday', 'friday', 'saturday', 'sunday')
_DAY_EN = re.compile(r'\b(' + '|'.join(_WEEKDAYS) + r')s?\b', re.I)
_DAY_VI = re.compile(r'\b(?:thứ\s+(hai|ba|tư|bốn|năm|sáu|bảy)|chủ\s+nhật)\b', re.I)
_DAY_IDS = {'hai': 0, 'ba': 1, 'tư': 2, 'bốn': 2, 'năm': 3, 'sáu': 4, 'bảy': 5, None: 6}


def consistent_weekdays(source, answer):
    """Preserve weekday order within a translated record, including bilingual evidence."""
    expected = [_WEEKDAYS.index(m[1].lower()) for m in _DAY_EN.finditer(source)]
    if not expected or _DAY_VI.search(source) or answer in source:
        return True
    actual = [_DAY_IDS[m[1]] for m in _DAY_VI.finditer(answer.casefold())]
    if not actual:
        return not re.match(r'^(?:on |every )?(?:' + '|'.join(_WEEKDAYS) + r')s?\b', source.strip(), re.I)
    return actual == expected


def translated_units(text):
    # Small models sometimes translate the sentence but leave count units in English.
    # Substitute only the unit. Numbers and all final claims are checked afterwards.
    text = re.sub(r'(?<=\d) (' + '|'.join(_COUNT_UNITS) + r')s?\b',
                  lambda m: ' ' + _COUNT_UNITS[m[1]], text)
    return re.sub(r'\b(mỗi|một) association\b', r'\1 hiệp hội', text)


@dataclass(frozen=True)
class DocumentAnswerValidator:
    quotes: tuple[EvidenceQuote, ...]
    maximum: int
    question: str
    max_sections: int = 8
    translating: bool = False
    failure_code = ErrorCode.ASSISTANT_INVALID_RESPONSE

    @property
    def repair_instruction(self):
        return ('Return JSON {"sections":[{"text":"answer paragraph","sources":[1]}]}. '
                f'Use at most {self.max_sections} paragraphs. '
                'Each paragraph must use only its cited source numbers. Preserve names, roles, emails and amounts. '
                'No outside facts. Empty sections means the supplied sources do not answer the question.')

    def validate(self, value):
        data = json_object(value)
        sections = data.get('sections')
        if set(data) != {'sections'} or not isinstance(sections, list) or len(sections) > self.max_sections:
            raise ExecutionError(self.failure_code)
        result = []
        for section in sections:
            if (not isinstance(section, dict) or set(section) != {'text','sources'}
                    or not isinstance(section['text'], str) or '\n\n' in section['text']
                    or not isinstance(section['sources'], list) or not 1 <= len(section['sources']) <= 4
                    or any(type(i) is not int or not 1 <= i <= len(self.quotes) for i in section['sources'])):
                raise ExecutionError(self.failure_code)
            if self.translating:
                section['text'] = translated_units(section['text'])
            indices = list(dict.fromkeys(section['sources']))
            evidence = '\n'.join(self.quotes[i-1].quote for i in indices)
            if not consistent_weekdays(evidence, section['text']):
                reject_output(self.failure_code, 'DOCUMENT_UNSUPPORTED_WEEKDAY')
            if not equations(section['text']) <= equations(evidence):
                reject_output(self.failure_code, 'DOCUMENT_UNSUPPORTED_EQUATION')
            if not set(DOCUMENT_CODE.findall(section['text'])) <= set(DOCUMENT_CODE.findall(evidence)):
                reject_output(self.failure_code, 'DOCUMENT_UNKNOWN_CODE')
            text = EvidenceBoundOutputValidator(AssistantOutputValidator(self.maximum, allow_english=True),
                len(indices), evidence, complete_dates=True, user_text=self.question).validate(section['text'].strip())
            repeated = ' '.join(words(text))
            if section is sections[-1] and text.endswith((':', '：')):
                reject_output(self.failure_code, 'DOCUMENT_INCOMPLETE_LIST')
            requested = ' '.join(words(self.question))
            if repeated and (repeated == requested or (text.endswith('?') and text not in evidence)):
                reject_output(self.failure_code, 'DOCUMENT_REPEATED_QUESTION')
            # Email identities must come from this paragraph's own quoted evidence.
            emails = re.findall(r'[\w.+-]+@[\w.-]+\.[A-Za-z]{2,}', text)
            if any(email.casefold() not in evidence.casefold() for email in emails):
                raise ExecutionError(self.failure_code)
            validate_preferred_language(text, self.failure_code)
            result.append(dict(text=text, sources=indices))
        if sum(len(row['text']) for row in result) + 2*max(0,len(result)-1) > self.maximum:
            raise ExecutionError(self.failure_code)
        return json.dumps({'sections': result}, ensure_ascii=False)


_MISSING_SOURCE = re.compile(
    r'\b(?:không|chưa) (?:được )?(?:tìm thấy|nêu|đề cập|ghi nhận|cung cấp)'
    r' (?:trong|ở) (?:các )?(?:tài liệu|nguồn)\b', re.I)


def own_words(content, citations):
    """The answer without what it copies from its sources: an English heading or title is the document's language, not the answer's."""
    sources = [' '.join(citation.excerpt.split()).casefold() for citation in citations or ()]
    if not sources:
        return content
    lines = [_own(line, sources) for line in content.splitlines()]
    # An answer that is nothing but a copy still has to be in Vietnamese.
    return '\n'.join(lines) if any(re.search(r'\w', line) for line in lines) else content


FILE_NAME = re.compile(r'[\w<>()&-]+(?: [\w<>()&-]+){0,6}\.(?:xlsx?|docx?|pptx?|pdf|csv|txt|json|ya?ml|md|sql|png|jpe?g|zip)\b', re.I)


def without_files(text, source):
    """The text without the file names it takes from its source: "Report5_Unit Test_<Service>.xls" belongs to no language."""
    source = source.casefold()

    def named(match):
        parts = match[0].split(' ')
        at = next((index for index in range(len(parts)) if ' '.join(parts[index:]).casefold() in source), len(parts))
        return ' '.join(parts[:at])
    return FILE_NAME.sub(named, text)


def _own(line, sources):
    def copied(text):
        text = ' '.join(text.split()).casefold().rstrip('.;')
        return bool(text) and any(text in source for source in sources)
    line = re.sub(r'^\s*[-•*]\s+', '', line)
    if copied(line):  # As a whole, before its asides are taken out.
        return ''
    line = without_files(line, '\n'.join(sources))
    # “I. Record of Changes”: a short quotation is a name; a long one has to be in the source.
    line = re.sub(r'“([^”\n]+)”', lambda match: '“”' if len(match[1]) <= 80 or copied(match[1]) else match[0], line)
    line = re.sub(r'\(([^()\n]{12,})\)', lambda match: '' if copied(match[1]) else match[0], line)
    if ' | ' in line:  # A row of a table: what each cell copies is a value of the document.
        cells = (cell.partition(': ') for cell in line.split(' | '))
        # "Winner chosen by" is what the document calls the column: the row stays, whatever is translated in it.
        return ' | '.join((separator if copied(head) else head + separator) + ('' if copied(value) else value) for head, separator, value in cells)
    head, separator, value = line.partition(': ')
    if separator and copied(value):
        line = head + separator
    elif separator and len(head.split()) < 8 and copied(f'{head}:'):
        line = value
    return ' '.join(part for part in re.split(r'(?<=[.!?])\s+(?=[A-Z])', line) if len(part.split()) < 4 or not copied(part))


_BOLD_NAME = re.compile(r'(\s*(?:[-•*]\s+)?)\*\*([^*“”\n]{1,80})\*\*(?=:|$)')


def in_vietnamese(content, citations):
    """(content, citations) with only what is written in Vietnamese or copied from the sources; None when nothing is left.

    One heading or sentence that stayed in another language must not cost the reader the whole answer: a heading is
    quoted as the name it is, a sentence is left out, and the citations keep pointing at the paragraphs as they now read.
    """
    if mostly_vietnamese(own_words(content, citations)):
        return content, citations
    sources = [' '.join(citation.excerpt.split()).casefold() for citation in citations or ()]

    def readable(line):
        return mostly_vietnamese(_own(line, sources)) if re.search(r'[^\W\d_]', _own(line, sources)) else True
    paragraphs, told = {}, False
    for paragraph in content.split('\n\n'):
        lines = []
        for line in paragraph.splitlines():
            if not readable(line):
                line = _BOLD_NAME.sub(r'\1**“\2”**', line, count=1)
            if not readable(line):
                mark = re.match(r'\s*(?:[-•*]\s+)?(?:\*\*[^*\n]+\*\*: )?', line)[0]
                kept = [part for part in re.split(r'(?<=[.!?])\s+', line[len(mark):]) if readable(part)]
                line = mark + ' '.join(kept) if kept and readable(mark) else ''
                if not line:
                    continue
            lines.append(line)
        said = any(mostly_vietnamese(line) and not re.fullmatch(r'\s*(?:\*\*[^*]+\*\*|.*:)\s*', line) for line in lines)
        told = told or said
        # A title above nothing says nothing.
        paragraphs[paragraph] = '\n'.join(lines) if said or len(lines) == len(paragraph.splitlines()) else ''
    left = [replace(citation, supports=tuple(dict.fromkeys(filter(None, (paragraphs.get(text, text) for text in citation.supports)))))
            for citation in citations or ()]
    left = tuple(citation for citation, before in zip(left, citations or ()) if citation.supports or not before.supports)
    text = '\n\n'.join(filter(None, paragraphs.values()))
    return (text, left) if told and left and mostly_vietnamese(own_words(text, left)) else None


def answer_material(value, quotes, *, label_sources=False):
    """Attach trusted document labels only after validating each factual section."""
    sections = json.loads(value)['sections']
    # A failed lookup is not a fact supported by the nearest retrieved passage.
    # Preserve explicit statements in the source and mixed answers with real facts.
    if len(sections) == 1:
        text = sections[0]['text'].strip()
        if (_MISSING_SOURCE.search(text) and not re.search(r'[.!?]\s+', text)
                and not any(text.rstrip('.').casefold() in q.quote.casefold() for q in quotes)):
            raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
    if label_sources:
        # Label only cited entries, in the same order as the returned citations.
        # Document titles can be non-Vietnamese or contain arbitrary text.
        used = sorted({index for section in sections for index in section['sources']})
        positions = {index: str(i) for i, index in enumerate(used, 1)}
        for section in sections:
            labels = ', '.join(positions[index] for index in dict.fromkeys(section['sources']))
            if labels:
                text = section['text'].removeprefix('Theo tài liệu: ')
                section['text'] = f'Nguồn {labels} — {text}'
    content = '\n\n'.join(section['text'] for section in sections)
    citations, cited = [], []
    for index, quote in enumerate(quotes, 1):
        supports = tuple(section['text'] for section in sections if index in section['sources'])
        if supports:
            cited.append((quote, supports))
    for quote, supports in cited if label_sources else _joined(cited):
        hit = quote.hit
        citations.append(ContextCitation(hit.source_type, hit.external_source_id, hit.external_document_id,
            hit.title, cited_excerpt(quote), hit.score, hit.source_version, supports))
    return content, tuple(citations)
