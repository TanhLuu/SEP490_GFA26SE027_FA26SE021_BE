"""Verbatim evidence selection and paragraph-to-source mapping for document workflows."""
from dataclasses import dataclass
import json
import re

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.assistant_grounding import words
from app.features.execution.output_validation import (
    AssistantOutputValidator, EvidenceBoundOutputValidator, strict_object, reject_output)
from app.features.execution.schemas import ContextCitation


def quote_selection_schema(source_count, *, source_only=False, limit=2):
    properties = {'source': {'type': 'integer', 'minimum': 1, 'maximum': source_count}}
    if not source_only:
        properties['quote'] = {'type': 'string', 'minLength': 24, 'maxLength': 1200}
    return {'type': 'object', 'properties': {'passages': {'type': 'array', 'maxItems': limit,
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


@dataclass(frozen=True)
class QuoteSelectionValidator:
    passages: tuple
    source_only: bool = False
    limit: int = 2
    failure_code = ErrorCode.ASSISTANT_INVALID_RESPONSE

    @property
    def repair_instruction(self):
        if self.source_only:
            return 'Return only JSON {"passages":[{"source":1}]} with supplied source numbers.'
        return 'Return only JSON {"passages":[{"source":1,"quote":"exact source text"}]}; use only supplied sources.'

    def validate(self, value):
        data = json_object(value)
        rows = data.get('passages')
        if set(data) != {'passages'} or not isinstance(rows, list) or len(rows) > self.limit:
            reject_output(self.failure_code,'DOCUMENT_JSON_SHAPE')
        fields = {'source'} if self.source_only else {'source', 'quote'}
        result = []
        for row in rows:
            if (not isinstance(row, dict) or set(row) != fields
                    or type(row['source']) is not int or not 1 <= row['source'] <= len(self.passages)):
                reject_output(self.failure_code,'DOCUMENT_SECTION_OR_QUOTE')
            if self.source_only and any(previous['source'] == row['source'] for previous in result):
                continue
            text = self.passages[row['source']-1].text
            quote = text if self.source_only else source_quote(row['quote'], text)
            result.append(dict(source=row['source'], quote=quote))
        return json.dumps({'passages': result}, ensure_ascii=False)


@dataclass(frozen=True)
class DocumentAnswerValidator:
    quotes: tuple[EvidenceQuote, ...]
    maximum: int
    question: str
    language: str
    max_sections: int = 8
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
            indices = list(dict.fromkeys(section['sources']))
            evidence = '\n'.join(self.quotes[i-1].quote for i in indices)
            text = EvidenceBoundOutputValidator(AssistantOutputValidator(self.maximum, allow_english=True),
                len(indices), evidence, complete_dates=True, user_text=self.question).validate(section['text'].strip())
            if text.endswith('?'):
                repeated = ' '.join(words(text))
                requested = ' '.join(words(self.question))
                if repeated and f' {repeated} ' in f' {requested} ':
                    reject_output(self.failure_code, 'DOCUMENT_REPEATED_QUESTION')
            # Email identities must come from this paragraph's own quoted evidence.
            emails = re.findall(r'[\w.+-]+@[\w.-]+\.[A-Za-z]{2,}', text)
            if any(email.casefold() not in evidence.casefold() for email in emails):
                raise ExecutionError(self.failure_code)
            from app.features.assistant.assistant_answer_language import validate_preferred_language
            validate_preferred_language(text, self.language, evidence, self.failure_code)
            result.append(dict(text=text, sources=indices))
        if sum(len(row['text']) for row in result) + 2*max(0,len(result)-1) > self.maximum:
            raise ExecutionError(self.failure_code)
        return json.dumps({'sections': result}, ensure_ascii=False)


def answer_material(value, quotes):
    sections = json.loads(value)['sections']
    content = '\n\n'.join(section['text'] for section in sections)
    citations = []
    for index, quote in enumerate(quotes, 1):
        supports = tuple(section['text'] for section in sections if index in section['sources'])
        if supports:
            hit = quote.hit
            citations.append(ContextCitation(hit.source_type, hit.external_source_id, hit.external_document_id,
                hit.title, quote.quote, hit.score, hit.source_version, supports))
    return content, tuple(citations)
