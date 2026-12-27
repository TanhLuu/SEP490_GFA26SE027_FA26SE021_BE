"""English text of a document for a member who reads Vietnamese, line by line and checked against the original."""
import asyncio
import json
import re

from app.core.errors import ErrorCode, ExecutionError
from app.core.vietnamese_policy import fold, mostly_vietnamese, vietnamese_word
from app.features.assistant.document_evidence import FILE_NAME, without_files
from app.features.assistant.grounded_reader import _compared, other_language
from app.features.assistant.meaning_check import _DAYS
from app.features.assistant.question_reasoning import FieldsValidator, SECTION_TRANSLATION_PROMPT, month_numbers
from app.features.execution.embeddings import cosine
from app.features.execution.output_validation import evidence_numbers
from app.features.execution.schemas import ExecutionRequest, Message

_CODE = re.compile(r'(?:[-•*]\s+(?:[^\W\d][^:.|]{0,40}: )?)?(?:[A-Z]{1,4}-?\d+\s*:\s*)?')  # "- LinkedIn: ", "LI-1: ".
_SENTENCES = re.compile(r'(?<=[.!?])\s+(?=[A-Z])')
_CLAUSES = re.compile(r'(?<=[;:])\s+|(?<=,)\s+(?=(?:then|and|but|so|which|while|where)\s)')
_ASIDE = re.compile(r'\([^()\n]{12,}\)')
_CITED = re.compile(r'\((?:sources?|see|ref\w*)\b[^()\n]{6,}\)', re.I)  # (Source: LinkedIn Help, What is LinkedIn and how can I use it?)
_PLAIN = re.compile(r'(\d{1,2}[.)]\s+)?([A-Z][^:.|“”]{2,40}): (.{1,160})')  # "Length: 45 minutes", "1) Hall of Ropes: knots and sails".
_LABELS = dict(pros='Ưu điểm', advantages='Ưu điểm', strengths='Điểm mạnh', cons='Nhược điểm', disadvantages='Nhược điểm', weaknesses='Điểm yếu')
_OURS = re.compile(r'Tài liệu không có mục nào tên “|Đây là toàn bộ nội dung |(?:Mục )?“[^”]+” có \d+ |Theo (?:tài liệu|“)|Tên file ghi |Tài liệu không ghi rõ file |\(Chỗ <|(?:Đúng, |Không phải \d+, )?(?:[Tt]ài liệu (?:viết|nêu|ghi|nhắc)|[Bb]ảng ở|“[^”]+” ghi) |Ở “|\(Không thấy tài liệu |\(Phần dài chỉ ghi '
                   r'|\w+(?: \w+)? (?:nhất|hơn) (?:là (?:mục )?“|theo từng bảng)|(?:Đúng|Không), (?:mục )?“|- Bảng ở “|Tổng ở |Giống nhau ở “|“[^”]+” (?:viết tắt của|trong tài liệu là) “|Tài liệu không (?:giải thích riêng|ghi rõ ai) |(?:Không, h|H)ai bên bằng nhau')  # Written by the server around a list or a section.
_LABEL = re.compile(rf"({'|'.join(_LABELS)})\s*:\s*", re.I)
_WORDS = re.compile(r'[^\W\d_]+')
_ACRONYM = re.compile(r'\b[A-Z]{2,5}\b')  # AI, SA, PDF.
_PRODUCT = re.compile(r'\b[A-Z][a-z]+[A-Z]\w*\b')  # BizConnect, LinkedIn.
_CLUB = re.compile(r'\b(?:associations?|memberships?|chapters?|clubs?|unions?)\b', re.I)
_LEFT = re.compile(r'\b(?:every|each|with|the|and|of|are|is|was|were|which|that|this|these|from|must|shall|should|have|has|been)\b')  # A word the model skipped.
_NAMES, _CELLS, _PLACED = 48, 14, 6  # Names, long cells and labels in their place translated for one answer.
_ALIKE, _FEW_ALIKE, _BRIEF = .62, .8, 60  # How alike a short line and its translation are, and one of up to four words: "trạm ga cũ" is .72 near to "the old mill".
_SHORT = 120  # A line that is translated together with what it is about.
_SECONDS = 40  # What is not translated by then stays as the document writes it.
_COUNTED = dict(three='ba', four='bốn', five='năm', six='sáu', seven='bảy', eight='tám', nine='chín', ten='mười', eleven='mười một', twelve='mười hai')


# Words with one meaning that a small model takes for their neighbour: "Friday" for "thứ Năm", a "President" for a "Bí thư".
FIXED = {day: (name.replace('(?:', '').split('|')[0], name) for day, name in _DAYS.items()} | {word: (meaning.split('|')[0], meaning) for word, meaning in (pair.split(' = ') for pair in (
    'vice president = phó chủ tịch;president = chủ tịch|tổng thống|hội trưởng|hiệu trưởng;chairman = chủ tịch|chủ tọa|chủ trì;chairperson = chủ tịch|chủ tọa|chủ trì;secretary = thư ký|bí thư|bộ trưởng;treasurer = thủ quỹ;chief accountant = kế toán trưởng;'
    'accountant = kế toán;auditor = kiểm toán|kiểm tra;director = giám đốc|đạo diễn;north = bắc;south = nam;east = đông;west = tây').split(';'))}
OFFICES = FIXED.keys() - _DAYS.keys() - {'north', 'south', 'east', 'west'}
_FIXED = re.compile(rf"\b(?:{'|'.join(FIXED)})(?=s?\b)", re.I)


def fixed_words(text):
    """The words of an English text with one meaning, "vice president" and not its "president"; "South Korea" is a name."""
    return {match[0].casefold() for match in _FIXED.finditer(text) if match[0].casefold() not in ('north', 'south', 'east', 'west') or match[0].islower()}


def keeps_fixed(text, source):
    return all(re.search(rf'\b(?:{FIXED[word][1]}|{word})\b', text, re.I) for word in fixed_words(source))


_COUNTS = dict(one='một', two='hai') | _COUNTED
_SPANS = dict(year='năm', month='tháng', week='tuần', day='ngày', hour='giờ', minute='phút', quarter='quý')
_MONTHS = dict(zip('january february march april may june july august september october november december'.split(),
                   (f'tháng {name}' for name in 'Một|Hai|Ba|Tư|Năm|Sáu|Bảy|Tám|Chín|Mười|Mười Một|Mười Hai'.split('|'))))
_WEEKDAYS = {day: 'Chủ nhật' if day == 'sunday' else 'thứ ' + name[4:].capitalize() for day, (name, _) in FIXED.items() if day in _DAYS}
_ORDERS = dict(first='đầu tiên', second='thứ hai', third='thứ ba', fourth='thứ tư', last='cuối cùng')
_OFTEN = dict(daily='ngày', weekly='tuần', monthly='tháng', quarterly='quý', yearly='năm', annually='năm', hourly='giờ')
_DAY, _SPAN, _COUNT = '|'.join(_WEEKDAYS), '|'.join(_SPANS), rf"{'|'.join(_COUNTS)}|\d+"
_SCHEDULE = re.compile(rf"""(?:on\ )?(?:
    (?:every|each)\ (?:(?P<span>{_SPAN})|(?P<day>{_DAY})|(?P<month>{'|'.join(_MONTHS)})|(?P<count>{_COUNT})\ (?P<spans>{_SPAN})s)
    |(?P<often>{'|'.join(_OFTEN)})|(?:(?P<once>once|twice)|(?P<times>{_COUNT})\ times)\ (?:an?|per|each|every)\ (?P<per>{_SPAN})
    |(?:the\ )?(?P<order>{'|'.join(_ORDERS)})\ (?P<nth>{_DAY})(?:\ (?:of|in)\ (?P<which>the|each|every|a)\ month)?
    |(?P<from>{_DAY})s?(?:\ ?(?P<link>to|and|-|–)\ ?(?P<until>{_DAY})s?)?
)(?:,?\ (?:at\ )?(?P<at>\d{{1,2}}:\d\d(?:\ ?[-–]\ ?\d{{1,2}}:\d\d)?))?""", re.I | re.X)


def scheduled(text):
    """How often or on which day, "every January", "last Friday of the month", said the one way there is; '' for any other text."""
    found = _SCHEDULE.fullmatch(' '.join(text.split()))
    if not found:
        return ''
    part = {name: value.casefold() for name, value in found.groupdict().items() if value}

    def count(word):
        return _COUNTS.get(word, word)
    if 'span' in part or 'often' in part:
        span = _SPANS[part['span']] if 'span' in part else _OFTEN[part['often']]
        told = f"{'mỗi' if span in ('giờ', 'phút') else 'hằng'} {span}"
    elif 'day' in part:
        told = f"{_WEEKDAYS[part['day']]} hằng tuần"
    elif 'month' in part:
        told = f"{_MONTHS[part['month']]} hằng năm"
    elif 'count' in part:
        told = f"{count(part['count'])} {_SPANS[part['spans']]} một lần"
    elif 'per' in part:
        told = f"{dict(once='một', twice='hai').get(part.get('once')) or count(part['times'])} lần mỗi {_SPANS[part['per']]}"
    elif 'order' in part:
        told = f"{_WEEKDAYS[part['nth']]} {_ORDERS[part['order']]}" + ('' if 'which' not in part else ' trong tháng' if part['which'] == 'the' else ' hằng tháng')
    else:
        told = _WEEKDAYS[part['from']] + ('' if 'until' not in part else f" {'và' if part['link'] == 'and' else 'đến'} {_WEEKDAYS[part['until']]}")
    return told + (f", {part['at']}" if 'at' in part else '')


def _figures(source):
    """The figures of an English text and those it writes as words: "twelve months" may be "12 tháng"."""
    return evidence_numbers(source) | {str(at) for at, count in enumerate(_COUNTED, 3) if re.search(rf'\b{count}\b', source, re.I)}


def foreign_lines(text):
    """The lines that need a translation. Table rows and fields ("Project Code: FA26SE021") stay as written."""
    def wanted(line):
        if field := re.fullmatch(r'\s*([-•*])[^:.]{1,40}: (.{1,120})', line):
            if field[1] == '•' or not re.search(r'[.!?;:)]$', line):
                return _stated(field[2])
        # "• feed the animals at 7 am": a point without a full stop.
        if point := re.fullmatch(r'\s*[-•*]\s+([^:]*[^:.!?;)])', line):
            return len(point[1].split()) >= (2 if point[1][0].islower() else 7)
        if plain := _PLAIN.fullmatch(line):
            return _stated(plain[3])
        return len(line.split()) >= 5 and bool(re.search(r'[.!?;:)]$', line.strip()))
    return [line for line in text.splitlines() if other_language(line) and not _OURS.match(line) and ' | ' not in line and wanted(line)]


def _cells(row):
    return [cell.partition(': ')[::2] if ': ' in cell else ('', cell) for cell in row.split(' | ')]


def _prose(cell):
    return len(cell.split()) >= 7 and other_language(cell)


def _stated(value):
    """"• Completion criteria: the highest passing level is recorded." says something; "• Contact: Anna Reed" is a value."""
    return _prose(value) or bool(value.rstrip()[-1:] in '.;!' or re.match(r'[a-z\d]|[A-Z]{3} \d', value)) and len(value.split()) > 1 and other_language(value) and bool(re.search(r'(?:^|\s)[a-z]{3,}', value))


def _name(line):
    """The heading, the opening of a list or the label a line consists of or begins with: "Functional testing", "• Test objective: …"."""
    bare = re.sub(r'^\s*[-•*]\s+', '', line).strip()
    if label := re.match(r'([A-Z][^:.|]{2,40}): \S', bare) if bare != line.strip() else None:
        return label[1]
    return bare.rstrip(':') if len(bare.split()) <= 8 and bare[:1].isupper() and not re.search(r'[.!?;,]$|: | \| |“', bare) else ''


async def _doubtful(grounded, command, told):
    """The short translations that say something else than the original, as "khẩu trang" for "gloves": the reader gets both."""
    # "Every Friday" and "ten years" have been compared word by word.
    told = {value: said for value, said in told.items() if not scheduled(value) and not re.fullmatch(rf"(?:every|each|on|the|by|and|s|one|two|{'|'.join(_COUNTED)}|(?:year|month|week|day|hour|minute)s?|\d+| )*", _FIXED.sub('', value), re.I)}
    vectors = await _compared(grounded, command, [*told, *told.values()]) if told else None
    return {told[value] for index, value in enumerate(told) if cosine(vectors[index], vectors[index + len(told)]) < (_FEW_ALIKE if len(value.split()) < 5 else _ALIKE)} if vectors else set()


class _Names:
    """Vietnamese names for the columns, short cells, labels and headings of one text; codes and proper names stay."""

    def __init__(self, grounded, command, text):
        from app.features.assistant.document_summary import Writer
        self.writer, self.told = Writer(grounded, command), {}
        self.rows = {line: _cells(re.sub(r'^- ', '', line)) for line in text.splitlines() if ' | ' in line and ': ' in line and other_language(line)}
        self.lines = {line: name for line in text.splitlines() if line not in self.rows and not _OURS.match(line) and (name := _name(line))}
        # "Length: 45 minutes" without a mark is read as a point; "Project Code: FA26SE021" stays.
        wanted = set(foreign_lines(text))
        self.plain = {line: (plain[1] or '', f'• {plain[2]}: {plain[3]}') for line in text.splitlines() if line not in self.rows and not _OURS.match(line) and (plain := _PLAIN.fullmatch(line))}
        fields = [_PLAIN.fullmatch(line)[2] for line in self.plain]
        self.plain = {line: point for line, point in self.plain.items() if line in wanted or fields.count(_PLAIN.fullmatch(line)[2]) > 1}
        self.lines |= {point: name for _, point in self.plain.values() if (name := _name(point))}

    async def read(self):
        from app.features.assistant.document_summary import known_name
        from app.features.assistant.summary_outline import as_named, native
        # "Test Level / Unit": a column below another one.
        columns = [part for row in self.rows.values() for name, _ in row for part in name.split(' / ')]
        cells = [(value, place) for row in self.rows.values() for place, (_, value) in enumerate(row) if not _prose(value)]
        # A label under several things ("Clothing: …") is an ordinary word.
        labels = [name for line, name in self.lines.items() if re.match(r'\s*•', line)]
        # What a table is about, and a single word or "BNI Connect" at the head of a line, is a name of its own.
        wanted = [*columns, *(value for value, place in cells if place and not _PRODUCT.fullmatch(value) or as_named(value) != value),
                  *(name for line, name in self.lines.items() if as_named(name) != name or line.strip().endswith(':') or labels.count(name) > 1)]
        for name in (*columns, *(value for value, _ in cells), *self.lines.values()):
            if known := known_name(name):
                self.told[name] = known
        short = [name for name in dict.fromkeys(wanted) if name not in self.told and len(name) <= 70 and re.search(r'[a-z]{3}', name) and not native(name)]
        if short:
            self.told |= await self.writer.names(short[:_NAMES])
            # "Library" is no "Sách": what a cell says is shown with the original when the two are not near.
            values = {value for value, _ in cells} & set(short) - set(columns)
            doubtful = await _doubtful(self.writer.grounded, self.writer.command, {value: self.told[value] for value in values if value in self.told})
            self.told |= {value: f'{self.told[value]} (“{value}”)' for value in values if self.told.get(value) in doubtful}
        # "Yearly output (MWh)" must not come back as "(GWh)": a unit is no word.
        self.told |= {name: re.sub(r'\s*\([^()]*\)$', '', self.told[name]) + unit[0] for name in columns if name in self.told and (unit := re.search(r' \((?![^()]*[a-z]{3})[^()]{1,12}\)$', name))}
        placed = {name: f'{name}: {value}' for row in reversed(self.rows.values()) for name, value in row if name and value}
        placed |= {name: re.sub(r'^\s*[-•*]\s+', '', line).strip() for line, name in self.lines.items() if labels.count(name) > 1}
        await self._in_place({name: line for name, line in placed.items() if name in short and name not in self.told})

    async def _in_place(self, placed):
        """"Watering" alone may be anything; in front of "by hand from the rain barrel" it is found."""
        from app.features.assistant.document_summary import _SAME_NAME
        told = {}
        for name, line in list(placed.items())[:_PLACED]:
            said = (await _vietnamese(self.writer.grounded, self.writer.command, line[:_SHORT]))[1]
            label = said.split(': ')[0].strip()
            if ': ' in said and label != name and 1 < len(label) <= 40 and mostly_vietnamese(label):
                told[name] = label[:1].upper() + label[1:]
        vectors = await _compared(self.writer.grounded, self.writer.command, [*told, *told.values()]) if told else None
        self.told |= {name: label for index, (name, label) in enumerate(told.items()) if vectors and cosine(vectors[index], vectors[index + len(told)]) >= _SAME_NAME}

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
        text, about = section['text'], section.pop('about', '')  # "Clothing" for "- Delivery driver: a yellow vest."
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
        # "First time: written warning": a short cell is translated behind the name of its column.
        cells, told = {value: name for row in names.rows.values() for name, value in row[1:] if name and value not in names.told and not _prose(value) and _stated(value)}, {}
        for value, name in list(cells.items())[:_CELLS]:
            used, said = await _vietnamese(grounded, command, f'{name}: {value}', club) if clock() < until else (None, '')
            usage = used or usage
            said = said.partition(': ')[2].rstrip('.')
            told |= {value: said} if said and evidence_numbers(value) <= evidence_numbers(said) <= _figures(value) and mostly_vietnamese(said) else {}
        doubtful = await _doubtful(grounded, command, told)
        names.told |= {value: f'{said} (“{value}”)' if said in doubtful else said for value, said in told.items()}
        lines, above, brief = [], '', {}
        for line in text.splitlines():
            if headed := re.fullmatch(r'Theo [^“]*(?:“[^”]*”, )?“([^”]{3,60})”:', line):
                above = re.sub(r'^[\d.]+ ', '', headed[1])
            if names.lines.get(line) == line.strip().rstrip(':') or re.match(r'\d+(?:\.\d+)+ [^.:|]{2,50}$', line):
                above = re.sub(r'^[\d.]+ ', '', line.strip()).rstrip(':')  # "Delivery driver" above "• Clothing: …".
            if line in names.rows:
                lines.append(names.row(line))
            elif line in wanted and clock() < until:
                plain = names.plain.get(line)
                line = plain[1] if plain else line
                used, said = await _line(grounded, command, line, names, club, above, about)
                said = plain[0] + said.removeprefix('• ') if plain else said
                usage = used or usage
                lines.append(said)
                value, told = (part.partition(': ')[2].rstrip('.') for part in (line, said))
                if re.match(r'\s*[-•*]\s', line) and 0 < len(value) <= _BRIEF and told not in ('', value):
                    brief[value] = told
            elif line in names.plain:
                lines.append(names.plain[line][0] + names.line(names.plain[line][1]).removeprefix('• '))
            else:
                lines.append(names.line(line))
        doubtful = await _doubtful(grounded, command, brief)
        original = {told: value for value, told in brief.items()}
        lines = [f'{line.rstrip(".")} (“{original[told]}”)' + '.' * line.endswith('.') if (told := line.partition(': ')[2].rstrip('.')) in doubtful else line for line in lines]
        section['text'] = '\n'.join(lines)
        if section['text'] != text:
            left = any(_prose(re.sub(r'^\s*[-•*]\s+|\(?“[^”]*”\)?', '', cell)) and not _OURS.match(line) for line in lines for _, cell in _cells(line))
            section['text'] += ('\n(Dịch từ bản tiếng Anh trong tài liệu. Chỗ chưa dịch được thì giữ nguyên văn.)' if left
                                else '\n(Dịch từ bản tiếng Anh trong tài liệu.)')
    return usage


async def _line(grounded, command, line, names, club, above='', about=''):
    mark = _CODE.match(line)[0]
    original, usage, field = line[len(mark):], None, re.fullmatch(r'\s*([-•*])\s+([^:.|]{2,41}): ', _CODE.match(line)[0])
    if name := names.lines.get(line):
        # What a thing is called stays behind its translation: a "Tetanus vaccine" is not known by the words a small model finds for it.
        told = names.told.get(name, name)
        mark = mark.replace(name, f'{told} (“{name}”)' if about and told != name and field and field[1] == '-' else told, 1)
    # A small model once turned "Pros" into "Nhược điểm": these labels are not left to it.
    if label := _LABEL.match(original):
        original = original[label.end():]
        mark += _LABELS[label[1].casefold()] + ': '
    sentences = _SENTENCES.split(original)
    text = ''
    if not field and above and (point := re.fullmatch(r'\s*([-•*])\s+', mark)) and ': ' not in original:
        field = point  # "• clean every room" below "Day carers:".

    async def behind():
        """"closed shoes and gloves" says more behind "Delivery driver – Clothing"."""
        place = above if field.lastindex < 2 else f'{above} – {field[2]}' if above and field[1] == '•' else f'{field[2]} – {about}' if about else field[2]
        used, told = await _vietnamese(grounded, command, f'{place}: {original}', club)
        told = ': '.join(told.split(': ')[max(1, told.count(': ') - original.count(': ')):])  # Without what it is about, however often it is said.
        return used, told if evidence_numbers(original) <= evidence_numbers(told) and mostly_vietnamese(told) else ''
    if field and len(original) <= _SHORT and not label:
        usage, text = await behind()
    if not text and not field and above and above not in names.told and re.search(rf'\b{re.escape(above)}\b', original, re.I) and len(above.split()) <= 5:
        # "The cat loft has shelves" below "Cat Loft": the room has a name, and is no "nhà kho của con mèo".
        usage, text = await _vietnamese(grounded, command, re.sub(rf'\b(?:(?:the|an?) )?{re.escape(above)}\b', above, original, flags=re.I), club, (above,))
        text = text if above in text else ''
    if text:
        pass
    elif len(sentences) < 2 or len(_ASIDE.findall(_CITED.sub('', original))) < 2:
        usage, text = await _vietnamese(grounded, command, original, club)
        if not text and not re.search(r'\bmembers?', original, re.I):
            # What a "member" is called makes no difference here, and the other wording may succeed.
            used, text = await _vietnamese(grounded, command, original, not club)
            usage = used or usage
        if not text and field and not label and _SHORT < len(original) <= 2 * _SHORT:
            used, text = await behind()
            usage = used or usage
    if not text and len(sentences) > 1:
        # One sentence the model gets wrong must not leave the whole paragraph in English.
        parts = []
        for sentence in sentences:
            used, part = await _vietnamese(grounded, command, sentence, club) if len(sentence.split()) >= 4 else (None, '')
            usage = used or usage
            parts.append(part or sentence)
        text = ' '.join(parts) if parts != sentences else ''
    elif not text and len(original) > 160 and len(clauses := [part for part in _CLAUSES.split(original) if part]) > 1:
        # Nor a long one of several clauses: "one script checks …, then runs three drills: …".
        parts = []
        for clause in clauses:
            used, part = await _vietnamese(grounded, command, clause, club) if len(clause.split()) >= 4 else (None, '')
            usage = used or usage
            parts.append(part or clause)
        text = ' '.join(parts) if sum(part != clause for part, clause in zip(parts, clauses)) > len(clauses) / 2 else ''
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


async def _vietnamese(grounded, command, source, club=True, named=()):
    """The translation of one line, '' when it does not hold up against the original. One that loses a name is asked for differently."""
    ahead, mark, last = source.rpartition(': ')
    if told := scheduled(last.rstrip('.')):
        return None, f"{ahead}{mark}{told}{'.' * last.endswith('.')}"
    source, files = _filed(source)
    kept = list(dict.fromkeys(_ACRONYM.findall(_ASIDE.sub('', source)) + _PRODUCT.findall(_ASIDE.sub('', source))))
    kept = [*named, *(name for name in kept if name != 'ID')]
    usage = None
    names = ', '.join(kept)
    from app.features.assistant.document_summary import translation_hints
    hints, fixed = translation_hints(source), '; '.join(f'{word} = {FIXED[word][0]}' for word in fixed_words(source))
    first = f"Dịch câu sau sang tiếng Việt{f' (giữ nguyên các từ {names})' if kept else ''}:\n"
    # What stands in brackets belongs where it stands; a reference is only copied. When the model loses its way in them, they follow the sentence.
    for request, reminder, aside in (*(((first, hints, _CITED),) if _ASIDE.search(_CITED.sub('', source)) else ()), (first, hints, _ASIDE),
                                     *(((first, f'\nBắt buộc: {fixed}.', _ASIDE),) if fixed else ()),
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
    told, stated = evidence_numbers(text), _figures(source)
    needed = evidence_numbers(re.sub(r'\b[A-Z]\d[A-Z]\b', '', source))  # "B2B" may be translated.
    if not (told <= stated | month_numbers(source) and needed <= told):
        # "1–3 s" is written "từ 1 đến 3 giây", "11.6/26.2" as "11,6/26,2": figure by figure.
        told, stated, needed = (evidence_numbers(re.sub(r'(?<=\d)\s*[–/-]\s*(?=\d)', ' ', part)) for part in (text, source, re.sub(r'\b[A-Z]\d[A-Z]\b', '', source)))
    faithful = (mostly_vietnamese(without_files(text, source)) and told <= stated | month_numbers(source) and needed <= told and len(text) >= .5 * len(source)
                and all(name in text for name in _PRODUCT.findall(source))
                and all(re.search(rf'\b{name}\b', text) for name in _ACRONYM.findall(source) if name != 'ID')  # "Tax ID" is "mã số thuế".
                and not re.search(r'[\u2e80-\u2fff\u3040-\u30ff\u4e00-\u9fff\uac00-\ud7af]', text))
    faithful = faithful and all(vietnamese_word(word) or fold(word) == word.casefold() or word in source for word in _WORDS.findall(text))
    faithful = faithful and keeps_fixed(text, source)
    # "chất khử} (bleach trong tiếng Việt là chất khử)": the model talks about its translation.
    faithful = faithful and not (re.search(r'[{}]', text) and not re.search(r'[{}]', source) or re.search(r'\b(?:trong|dịch sang) tiếng (?:Việt|Anh)\b', text) and not re.search(r'\b(?:Vietnamese|English)\b', source))
    faithful = faithful and all(glued in source for glued in re.findall(r'[^\W\d_]{2,}\.[^\W\d_]{2,}', text))  # "trong mục.directory"
    faithful = faithful and not _LEFT.search(re.sub(r'\([^()]*\)|[“"‘][^”"’]*[”"’]', '', text))
    # "nine workbooks" is no "bảy tập".
    faithful = faithful and all(re.search(rf'\b{word}\b|(?<!\d){at}(?!\d)', text, re.I) for at, (count, word) in enumerate(_COUNTED.items(), 3) if re.search(rf'\b{count}\b', source, re.I))
    faithful = faithful and not (re.search(r'\bmươi\b', text) and not re.search(r'\d|\b(?:twen|thir|for|fif|six|seven|eigh|nine)ty\b', source, re.I))
    if faithful and asides:
        text = f"{text} {' '.join(asides)}"
    return usage, text if faithful else ''
