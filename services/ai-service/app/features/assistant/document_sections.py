"""Resolve questions about real headings before passing their contents to a model."""
import re
from dataclasses import dataclass
from uuid import UUID

from app.features.assistant.assistant_grounding import body, words
from app.features.knowledge.context_chunker import outline_label

_KINDS = 'phan|chuong|muc|dieu|bai|lesson|chapter'
_NUMBER = r'(?:[0-9]+(?:\.[0-9]+)*[a-z]?|[ivxlcdm]+)'
_DOTTED_NUMBER = re.compile(r'(\d+(?:\.\d+)+[a-z]?)', re.I)
_NUMBERED = re.compile(rf'({_KINDS}) ({_NUMBER})(?: (.+))?')
_BARE_NUMBER = re.compile(rf'({_KINDS}) ({_NUMBER})')
_REFERENCE = rf'(?P<reference>(?:phan|chuong|muc|dieu(?! phoi vien\b)|(?:bai|lesson|chapter)(?= {_NUMBER}(?: |$))) .+?)'
_FILE = 'tai lieu|van ban|tep|file'
_DOCUMENT = rf'(?:(?: trong| o| cua) (?:(?:cac|hai|ba|\d+) )?(?:{_FILE})(?: nay| dang chon| da chon)?)?'
_INTRODUCTION = r'(?:hay )?(?:cho (?:toi|minh|em) biet|tom tat|giai thich|so sanh|doc)'
_CONTENT = r'(?:noi dung (?:cua )?)?'
_REQUESTS = (
    re.compile(rf'noi dung (?:cua )?{_REFERENCE}{_DOCUMENT}'),
    re.compile(rf'(?:{_INTRODUCTION} |hay )?{_CONTENT}{_REFERENCE}{_DOCUMENT}'
               rf' (?:neu|noi|ghi|quy dinh|de cap den|co noi dung|la) gi{_DOCUMENT}'),
    re.compile(rf'{_INTRODUCTION} {_CONTENT}{_REFERENCE}{_DOCUMENT}'),
    re.compile(rf'(?:con|vay|the)(?: thi)? {_REFERENCE}{_DOCUMENT} (?:thi )?sao'),
)
_CONTACT = re.compile(r'(?:(?:hoi|ve|can|muon) )?(.+?) (?:thi )?lien he (?:voi )?ai')
_CONTACT_FACT = re.compile(r'\b(?:dau moi|lien he|lien lac|dia chi|dien thoai|email|hotline)\b')


class SectionClarification(Exception):
    message = 'Có nhiều mục phù hợp. Bạn vui lòng ghi rõ số điều, chương hoặc tên tài liệu cần hỏi.'

    def __init__(self, message=None):
        self.message = message or self.message
        super().__init__(self.message)


@dataclass(frozen=True)
class SectionRequest:
    name: str
    contact: bool = False
    single_document: bool = False

    @property
    def numbered(self):
        """A whole reference or a conjunction of fully named numbers, e.g. Điều 6 và 7."""
        if self.contact:
            return ()
        parts = re.split(rf' va | (?=(?:{_KINDS}) {_NUMBER}(?: |$))', self.name)
        first = _BARE_NUMBER.fullmatch(parts[0])
        if not first:
            return ()
        expanded = [parts[0]] + [
            f'{first[1]} {part}' if re.fullmatch(_NUMBER, part) else part for part in parts[1:]
        ]
        return tuple(dict.fromkeys(expanded)) if all(_BARE_NUMBER.fullmatch(part) for part in expanded) else ()


@dataclass(frozen=True)
class Heading:
    document_id: UUID
    path: str
    label: str


def leading_section(question):
    """Only restrict a leading reference when no second scope is requested."""
    prefix, comma, rest = question.partition(',')
    if not comma or not rest.strip():
        return None
    title = section_text(prefix)
    if (re.search(r'\b(?:va|hoac|so sanh)\b', title)
            or re.search(rf'\b(?:{_KINDS}) \d', section_text(rest))):
        return None
    match = re.fullmatch(rf'(?:trong|theo|o) ({_KINDS}) (\d+(?:\.\d+)*)(?: [a-z ]+)?', title)
    return f'{match[1]} {match[2]}' if match else None


def section_request(question):
    text = section_text(question)
    single_document = bool(re.search(rf'\b(?:{_FILE}) nay\b', text))
    if reference := leading_section(question):
        return SectionRequest(reference, single_document=single_document)
    for pattern in _REQUESTS:
        match = pattern.fullmatch(text)
        if match:
            return SectionRequest(match['reference'], single_document=single_document)
    bare = SectionRequest(text)
    if bare.numbered:
        return bare
    contact = _CONTACT.fullmatch(text)
    return SectionRequest(contact[1], contact=True) if contact else None


def section_text(text):
    # Preserve section 7.1 as a single number, distinct from section 7.
    parts = [part.casefold() if index % 2 else ' '.join(words(part))
             for index, part in enumerate(_DOTTED_NUMBER.split(text))]
    return ' '.join(part for part in parts if part)


def headings(rows):
    found = set()
    for row in rows:
        header = row['header']
        if not header.startswith('[') or not header.endswith(']'):
            continue
        title = outline_label(row['title'])
        prefix = title + ' › ' if title else ''
        written_path = header[1:-1]
        if not written_path.startswith(prefix):
            continue
        path = written_path[len(prefix):].split(' › ')
        for index, written in enumerate(path):
            found.add(Heading(row['document_id'], '[' + prefix + ' › '.join(path[:index + 1]), section_text(written)))
    return tuple(sorted(found, key=lambda item: (item.document_id, item.path)))


def _matches(heading, name, *, contact):
    numbered = _NUMBERED.fullmatch(heading.label)
    reference = _BARE_NUMBER.fullmatch(name)
    if reference and reference[1] == 'muc' and re.fullmatch(r'\d+(?:\.\d+)*', reference[2]):
        if heading.label.split(' ', 1)[0] == reference[2]:
            return True
    if reference:
        return numbered is not None and numbered.groups()[:2] == reference.groups()
    caption = numbered[3] if numbered else heading.label
    if not contact and name == heading.label:
        return True
    requested = name if contact else name.partition(' ')[2]
    return bool(caption and requested == caption)


def match_sections(request, outline):
    numbers = request.numbered
    references = numbers or (request.name,)
    scopes = []
    for reference in references:
        matches = [heading for heading in outline if _matches(heading, reference, contact=request.contact)]
        if not matches:
            return ()
        # A parent and a matching descendant describe the same selected branch.
        branches = [item for item in matches if not any(
            item.document_id == other.document_id and item.path.startswith(other.path + ' › ')
            for other in matches)]
        documents = {item.document_id for item in branches}
        if len(documents) < len(branches) or (request.single_document and len(documents) > 1):
            raise SectionClarification
        scopes.extend(branches)
    return tuple(dict.fromkeys(scopes))


def names_section(question, hits):
    """"Điều 12", or a heading of these documents. "Điều kiện gia nhập là gì" and "còn mức phạt thì sao" name neither."""
    lookup = section_request(question)
    return bool(lookup and (lookup.numbered or match_sections(lookup, headings(
        dict(document_id=hit.document_id, title=hit.title, header=hit.content.split('\n', 1)[0]) for hit in hits))))


def numbered_outline_covers(outline, documents, numbers):
    """Only infer a missing heading when the selected files expose its outline level."""
    if not numbers or not documents:
        return False
    kinds = {number.split()[0] for number in numbers}
    present = {
        (heading.document_id, match[1])
        for heading in outline if (match := _NUMBERED.fullmatch(heading.label))
    }
    return all((document, kind) in present for document in documents for kind in kinds)


def mentions_number(content, number):
    return f' {number} ' in (' ' + section_text(body(content)) + ' ')


def has_contact_evidence(hits):
    return any(_CONTACT_FACT.search(' '.join(words(body(hit.content)))) for hit in hits)
