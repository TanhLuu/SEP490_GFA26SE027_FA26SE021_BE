"""English text of a document for a member who reads Vietnamese, line by line and checked against the original."""
import asyncio
import json
import re

from app.core.errors import ErrorCode, ExecutionError
from app.core.vietnamese_policy import fold, mostly_vietnamese, vietnamese_word
from app.features.assistant.document_evidence import FILE_NAME, without_files
from app.features.assistant.grounded_reader import other_language
from app.features.assistant.question_reasoning import FieldsValidator, SECTION_TRANSLATION_PROMPT, month_numbers
from app.features.execution.output_validation import evidence_numbers
from app.features.execution.schemas import ExecutionRequest, Message

_CODE = re.compile(r'(?:[-•*]\s+(?:[^\W\d][^:.|]{0,40}: )?)?(?:[A-Z]{1,4}-?\d+\s*:\s*)?')  # "- LinkedIn: ", "LI-1: ".
_SENTENCES = re.compile(r'(?<=[.!?])\s+(?=[A-Z])')
_ASIDE = re.compile(r'\([^()\n]{12,}\)')
_CITED = re.compile(r'\((?:sources?|see|ref\w*)\b[^()\n]{6,}\)', re.I)  # (Source: LinkedIn Help, What is LinkedIn and how can I use it?)
_LABELS = dict(pros='Ưu điểm', advantages='Ưu điểm', strengths='Điểm mạnh', cons='Nhược điểm', disadvantages='Nhược điểm', weaknesses='Điểm yếu')
_OURS = re.compile(r'(?:Mục )?“[^”]+” có \d+ |Theo (?:tài liệu|“)|(?:Đúng, |Không phải \d+, )?(?:[Tt]ài liệu (?:viết|nêu|ghi|nhắc)|[Bb]ảng ở|“[^”]+” ghi) |Ở “')  # Written by the server around a list or a section.
_LABEL = re.compile(rf"({'|'.join(_LABELS)})\s*:\s*", re.I)
_WORDS = re.compile(r'[^\W\d_]+')
_ACRONYM = re.compile(r'\b[A-Z]{2,5}\b')  # AI, SA, PDF.
_PRODUCT = re.compile(r'\b[A-Z][a-z]+[A-Z]\w*\b')  # BizConnect, LinkedIn.
_CLUB = re.compile(r'\b(?:associations?|memberships?|chapters?|clubs?|unions?)\b', re.I)
_LEFT = re.compile(r'\b(?:every|each|with|the|and|of|are|is|was|were|which|that|this|these|from|must|shall|should|have|has|been)\b')  # A word the model skipped.
_NAMES, _CELLS = 48, 14  # Names and long cells translated for one answer.
_SECONDS = 40  # What is not translated by then stays as the document writes it.
_COUNTED = dict(three='ba', four='bốn', five='năm', six='sáu', seven='bảy', eight='tám', nine='chín', ten='mười', eleven='mười một', twelve='mười hai')


def foreign_lines(text):
    """The lines that need a translation. Table rows and fields ("Project Code: FA26SE021") stay as written."""
    return [line for line in text.splitlines() if other_language(line) and not _OURS.match(line) and ' | ' not in line and len(line.split()) >= 5
            and re.search(r'[.!?;:)]$', line.strip()) and not ((field := re.fullmatch(r'\s*•[^:.]{1,40}: (.{1,120})', line)) and not _prose(field[1]))]


def _cells(row):
    return [cell.partition(': ')[::2] if ': ' in cell else ('', cell) for cell in row.split(' | ')]


def _prose(cell):
    return len(cell.split()) >= 7 and other_language(cell)


def _name(line):
    """The heading, the opening of a list or the label a line consists of or begins with: "Functional testing", "• Test objective: …"."""
    bare = re.sub(r'^\s*[-•*]\s+', '', line).strip()
    if label := re.match(r'([A-Z][^:.|]{2,40}): \S', bare) if bare != line.strip() else None:
        return label[1]
    return bare.rstrip(':') if len(bare.split()) <= 8 and bare[:1].isupper() and not re.search(r'[.!?;,]$|: | \| |“', bare) else ''


class _Names:
    """Vietnamese names for the columns, short cells, labels and headings of one text; codes and proper names stay."""

    def __init__(self, grounded, command, text):
        from app.features.assistant.document_summary import Writer
        self.writer, self.told = Writer(grounded, command), {}
        self.rows = {line: _cells(re.sub(r'^- ', '', line)) for line in text.splitlines() if ' | ' in line and ': ' in line and other_language(line)}
        self.lines = {line: name for line in text.splitlines() if line not in self.rows and not _OURS.match(line) and (name := _name(line))}

    async def read(self):
        from app.features.assistant.document_summary import known_name
        from app.features.assistant.summary_outline import as_named, native
        # "Test Level / Unit": a column below another one.
        columns = [part for row in self.rows.values() for name, _ in row for part in name.split(' / ')]
        cells = [(value, place) for row in self.rows.values() for place, (_, value) in enumerate(row) if not _prose(value)]
        # What a table is about, and a single word or "BNI Connect" at the head of a line, is a name of its own.
        wanted = [*columns, *(value for value, place in cells if place and not _PRODUCT.fullmatch(value) or as_named(value) != value),
                  *(name for line, name in self.lines.items() if as_named(name) != name or line.strip().endswith(':'))]
        for name in (*columns, *(value for value, _ in cells), *self.lines.values()):
            if known := known_name(name):
                self.told[name] = known
        short = [name for name in dict.fromkeys(wanted) if name not in self.told and len(name) <= 70 and re.search(r'[a-z]{3}', name) and not native(name)]
        if short:
            self.told |= await self.writer.names(short[:_NAMES])

    def row(self, line):
        mark = '- ' if line.startswith('- ') else ''
        return mark + ' | '.join((' / '.join(self.told.get(part, part) for part in name.split(' / ')) + ': ' if name else '') + self.told.get(value, value)
                                 for name, value in self.rows[line])

    def line(self, line):
        """A heading keeps its own wording behind the translation: the reader may ask for it by that name."""
        name = self.lines.get(line)
        said = self.told.get(name)
        if not said:
            return line
        alone = re.sub(r'^\s*[-•*]\s+', '', line).strip() == name
        return line.replace(name, f'{said} (“{name}”)' if alone and not line.strip().endswith(':') else said, 1)


async def sections_in_vietnamese(grounded, command, sections):
    """Translate what is in English. A line whose translation fails its checks stays as the document writes it."""
    usage, clock = None, asyncio.get_running_loop().time
    until = clock() + _SECONDS
    for section in sections:
        text = section['text']
        # "Three members carry out the testing" are no "hội viên": only where the section speaks of an association.
        club, names, wanted = bool(_CLUB.search(text)), _Names(grounded, command, text), set(foreign_lines(text))
        if not wanted and not names.rows and not names.lines:
            continue
        await names.read()
        usage = names.writer.usage or usage
        long = list(dict.fromkeys(value for row in names.rows.values() for _, value in row if _prose(value)))
        for value in long[:_CELLS]:
            used, said = await _vietnamese(grounded, command, value, club) if clock() < until else (None, '')
            usage = used or usage
            names.told |= {value: said} if said else {}
        lines = []
        for line in text.splitlines():
            if line in names.rows:
                lines.append(names.row(line))
            elif line in wanted and clock() < until:
                used, said = await _line(grounded, command, line, names, club)
                usage = used or usage
                lines.append(said)
            else:
                lines.append(names.line(line))
        section['text'] = '\n'.join(lines)
        if section['text'] != text:
            left = any(_prose(re.sub(r'^\s*[-•*]\s+|\(?“[^”]*”\)?', '', cell)) and not _OURS.match(line) for line in lines for _, cell in _cells(line))
            section['text'] += ('\n(Dịch từ bản tiếng Anh trong tài liệu. Chỗ chưa dịch được thì giữ nguyên văn.)' if left
                                else '\n(Dịch từ bản tiếng Anh trong tài liệu.)')
    return usage


async def _line(grounded, command, line, names, club):
    mark = _CODE.match(line)[0]
    original, usage = line[len(mark):], None
    mark = mark.replace(name, names.told.get(name, name), 1) if (name := names.lines.get(line)) else mark
    # A small model once turned "Pros" into "Nhược điểm": these labels are not left to it.
    if label := _LABEL.match(original):
        original = original[label.end():]
        mark += _LABELS[label[1].casefold()] + ': '
    sentences = _SENTENCES.split(original)
    text = ''
    if len(sentences) < 2 or len(_ASIDE.findall(_CITED.sub('', original))) < 2:
        usage, text = await _vietnamese(grounded, command, original, club)
    if not text and len(sentences) > 1:
        # One sentence the model gets wrong must not leave the whole paragraph in English.
        parts = []
        for sentence in sentences:
            used, part = await _vietnamese(grounded, command, sentence, club) if len(sentence.split()) >= 4 else (None, '')
            usage = used or usage
            parts.append(part or sentence)
        text = ' '.join(parts) if parts != sentences else ''
    return usage, mark + text if text else names.line(line)


def _spaced(text, source):
    """"mộtreference", "việcNetworking": the space the model leaves out between a Vietnamese word and an English one."""
    known = {word.casefold() for word in _WORDS.findall(source)}

    def apart(match):
        word = match[0]
        if vietnamese_word(word) or word.casefold() in known:
            return word
        # "thànhviên": two Vietnamese words written as one.
        return next((f'{word[:i]} {word[i:]}' for i in range(2, len(word) - 1) if vietnamese_word(word[:i])
                     and (len(word) - i > 2 and word[i:].casefold() in known or not word.isascii() and vietnamese_word(word[i:]))), word)
    text = _WORDS.sub(apart, text)
    return re.sub(r'(?<![\w-])(\d[\d.,]*)([a-zA-Z]{4,})', lambda match: match[0] if match[0] in source else f'{match[1]} {match[2]}', text)  # "385cases"


def _filed(source):
    """(the text with a code for every file name in it, {code: file name}): a name of a file is copied, never translated."""
    files = {}

    def coded(match):
        parts = match[0].split(' ')
        at = next((index for index, part in enumerate(parts) if re.search(r'[_\d]', part)), None)
        if at is None:  # "… is kept in Load Test Report.xlsx": the words with a capital letter in front of the ending.
            at = len(parts) - 1
            while at and parts[at - 1][:1].isupper():
                at -= 1
        lead = re.match(r'\(*', parts[at])[0]
        code = f'Tep{chr(65 + len(files))}'
        files[code] = ' '.join(parts[at:])[len(lead):]
        return ' '.join((*parts[:at], lead + code))
    return (FILE_NAME.sub(coded, source), files) if len(FILE_NAME.findall(source)) <= 20 else (source, {})


async def _vietnamese(grounded, command, source, club=True):
    """The translation of one line, '' when it does not hold up against the original. One that loses a name is asked for differently."""
    source, files = _filed(source)
    kept = list(dict.fromkeys(_ACRONYM.findall(_ASIDE.sub('', source)) + _PRODUCT.findall(_ASIDE.sub('', source))))
    kept = [name for name in kept if name != 'ID']
    usage = None
    names = ', '.join(kept)
    from app.features.assistant.document_summary import translation_hints
    hints = translation_hints(source)
    first = f"Dịch câu sau sang tiếng Việt{f' (giữ nguyên các từ {names})' if kept else ''}:\n"
    # What stands in brackets belongs where it stands; a reference is only copied. When the model loses its way in them, they follow the sentence.
    for request, reminder, aside in (*(((first, hints, _CITED),) if _ASIDE.search(_CITED.sub('', source)) else ()), (first, hints, _ASIDE),
                                     *((('', f' Bắt buộc giữ nguyên các từ: {names}.', _ASIDE),) if kept else ()), ('', '', _ASIDE)):
        used, text = await _translated(grounded, command, source, request, reminder, club, aside)
        usage = used or usage
        if text:
            break
    for code, name in files.items():
        text = text.replace(code, name)
    return usage, text


async def _translated(grounded, command, source, opening, reminder, club=True, aside=_ASIDE):
    prompt = SECTION_TRANSLATION_PROMPT
    from app.features.assistant.document_summary import latin_text
    instruction = prompt.instruction if club else prompt.instruction.replace('member = hội viên', 'member = thành viên')
    asides = aside.findall(source)
    source = re.sub(r'\s+(?=[.,;])', '', aside.sub('', source)) if asides else source
    request = ExecutionRequest(tenant_id=command.tenant_id, correlation_id=command.correlation_id, capability=prompt.key,
        requested_max_output_tokens=min(768, 120 + len(source)), messages=(
            Message(role='system', content=instruction + reminder), Message(role='user', content=opening + source)))
    try:
        usage = await grounded.execution.execute(request, prompt=prompt, response_schema=latin_text(min(900, 60 + 2 * len(source))),
            validator=FieldsValidator(('text',)), repair_invalid_output=False)
    except ExecutionError as error:
        if error.code not in {ErrorCode.ASSISTANT_INVALID_RESPONSE, ErrorCode.OUTPUT_TRUNCATED}:
            raise
        return None, ''
    text = re.sub(r'(?<=[.!?])(?=[A-ZĐÀ-Ỹ][a-zà-ỹ])', ' ', ' '.join(json.loads(usage.content)['text'].split()))
    text = _spaced(text, source)
    for name in set(_PRODUCT.findall(source)):
        text = re.sub(rf'\b{name}\b', name, text, flags=re.I)  # "Linkedin"
    told, stated = evidence_numbers(text), evidence_numbers(source)
    needed = evidence_numbers(re.sub(r'\b[A-Z]\d[A-Z]\b', '', source))  # "B2B" may be translated.
    if not (told <= stated | month_numbers(source) and needed <= told):
        # "1–3 s" is written "từ 1 đến 3 giây", "11.6/26.2" as "11,6/26,2": figure by figure.
        told, stated, needed = (evidence_numbers(re.sub(r'(?<=\d)\s*[–/-]\s*(?=\d)', ' ', part)) for part in (text, source, re.sub(r'\b[A-Z]\d[A-Z]\b', '', source)))
    faithful = (mostly_vietnamese(without_files(text, source)) and told <= stated | month_numbers(source) and needed <= told and len(text) >= .5 * len(source)
                and all(name in text for name in _PRODUCT.findall(source))
                and all(re.search(rf'\b{name}\b', text) for name in _ACRONYM.findall(source) if name != 'ID')  # "Tax ID" is "mã số thuế".
                and not re.search(r'[\u3040-\u30ff\u4e00-\u9fff\uac00-\ud7af]', text))
    faithful = faithful and all(vietnamese_word(word) or fold(word) == word.casefold() or word in source for word in _WORDS.findall(text))
    faithful = faithful and not _LEFT.search(re.sub(r'\([^()]*\)|[“"‘][^”"’]*[”"’]', '', text))
    # "nine workbooks" is no "bảy tập".
    faithful = faithful and all(re.search(rf'\b{word}\b|(?<!\d){at}(?!\d)', text, re.I) for at, (count, word) in enumerate(_COUNTED.items(), 3) if re.search(rf'\b{count}\b', source, re.I))
    if faithful and asides:
        text = f"{text} {' '.join(asides)}"
    return usage, text if faithful else ''
