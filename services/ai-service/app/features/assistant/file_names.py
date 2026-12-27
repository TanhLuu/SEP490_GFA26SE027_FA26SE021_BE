"""The files a document names: "tên các file kiểm thử là gì", "số liệu đo nằm ở file nào".

A small model translates such a name, cuts it at a space or takes it for no answer at all. Here the server reads the names, with
what the document says each of them holds, and gives those the question is about as they are written.
"""
from dataclasses import dataclass
import re

from app.core.vietnamese_policy import fold, is_vietnamese_prose
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.document_sections import section_text
from app.features.assistant.document_summary import known_name
from app.features.assistant.grounded_reader import _compared, other_documents
from app.features.assistant.numbered_sections import _path, caption, document_reference, inner_sections, scoped_hits
from app.features.assistant.question_followup import _Words
from app.features.assistant.section_translation import sections_in_vietnamese
from app.features.assistant.translated_topics import _AROUND, _meant, _quoted, in_english, Wording
from app.features.execution.embeddings import cosine

_ENDINGS = 'xlsx?|xlsm|csv|docx?|dotx|pdf|pptx?|txt|md|json|xml|ya?ml|sql|zip|rar|7z|png|jpe?g|gif|svg|mp[34]|exe|apk|msi|py|ipynb|drawio|vsdx|html?|log'
_ENDING = re.compile(rf'[^\s|;,:()“”"•]*(?:[^\s|;,:()“”"•.]\.(?:{_ENDINGS})|_[^\s|;,:()“”"•]*\.r)(?![\w-])(?!\.\w)', re.I)
_BREAK = re.compile(r'[|;,:()“”"•]|(?<=\s)[-–—](?=\s)')
# The words a sentence puts in front of a name; "và" may also be within one, unless what follows is written as one.
_LEADING = frozenset('file files tep tin named called ten la is are in of see xem trong tai o the theo from tu mau ban'.split())
_JOINING = _LEADING | frozenset('and or va hoac voi with'.split())
_TAIL = re.compile(r'(?:\s+(?:nằm|trong|ở|tại|tệp|tập|tin|file|là|xem|theo|có|tên|in|the|of|see|is|at|named|called|sheet))+$', re.I)
_HEAD = re.compile(r'^[\s.,;:–-]*(?:(?:[•*+]|\d{1,2}[.)]|[a-zđ][.)])\s+)?(?:(?:và|and|hoặc|or)(?:\s+|$))?', re.I)
_COUNTED = dict(one=1, two=2, three=3, four=4, five=5, six=6, seven=7, eight=8, nine=9, ten=10, eleven=11, twelve=12)
_UNITS = dict(workbook='file Excel', file='file', page='trang', row='dòng', sheet='trang tính', slide='trang chiếu', image='ảnh', photo='ảnh')
_NOTE = re.compile(rf"({'|'.join(_COUNTED)}|\d[\d.,]*) ({'|'.join(_UNITS)})s?", re.I)
_MOST, _FEW = 24, 12
_ALIKE, _AHEAD = {True: .63, False: .69}, .04  # The topic and its translation together with what a file is called, and how far ahead of the next file.
_LONG = 5  # A list of up to five files is quickly read: only one that is clearly meant is picked out of it.
# "Kết quả kiểm thử tải" and "chi tiết kiểm thử tải" are in the file of the "Load Test".
_WHAT_IT_HOLDS = re.compile(r'^(?:(?:kết quả|chi tiết|nội dung|thông tin|số liệu|dữ liệu|danh sách|ket qua|chi tiet|noi dung|thong tin|so lieu|du lieu|danh sach)(?: của| về| cua| ve)? )+(?=\S)', re.I)
_CALLED_FILES = re.compile(r'\s+(?:files?|documents?|attachments?)$|^(?:files?|attached)\s+(?:for|of)\s+', re.I)

_FILE = r'(?:files?|tep tin|tep|tap tin|workbooks?|bang tinh)'
_PAPER = r'(?:reports?|bao cao|bieu mau|phu luc|tai lieu)'  # Also said of what is no file, so only its name asks for one.
_SOME = r'(?:(?:tat ca|toan bo) )?(?:(?:cac|nhung|tung|moi|may) )?'
_FORMS = tuple(re.compile(pattern) for pattern in (
    rf'(?:.*? )?ten (?:goi )?(?:cua )?{_SOME}(?:{_FILE}|{_PAPER})(?P<topic>(?: .+?)??)(?: (?:la|gom|co|goi la)(?: nhung)?(?: (?:cai )?(?:gi|nao))| nao)?',
    rf'{_SOME}(?:{_FILE}|{_PAPER})(?P<topic>(?: .+?)??)(?: (?:co|mang|duoc dat|dat))? ten(?: goi)?(?: (?:la|nhu))? (?:gi|the nao|nao)',
    rf'(?:(?:hay|cho|toi|minh|em|biet|xem|giup|trong|tai lieu|bao cao|van ban|nay|thi) )*(?:co|gom|liet ke|ke ten|ke ra|ke|neu|danh sach|xem|nhung|cac) '
    rf'(?:(?:ra|nhung|cac|tat ca|toan bo) )*(?:{_FILE}|reports?)(?P<topic>(?: .+?)??)(?: nao)?(?: (?:kem theo|dinh kem|di kem|trong tai lieu))?',
    rf'(?:muon (?:xem|biet|tim|doc|lay) )?(?P<topic>.+?)(?: (?:thi|phai|nam|duoc|ghi|luu|xem|de|co|viet|thuoc|gom|bao gom|di kem|kem|dung|su dung|mo|doc|tim))*(?: (?:o|trong|tai|vao|la|theo))*(?: (?:nhung|cac))? {_FILE}(?: (?:excel|word|pdf))? nao',
    rf'{_FILE} nao (?:ghi|chua|luu|co|noi|la|viet|de|dung)(?: (?:lai|ve|cho))? (?P<topic>.+)'))
_LISTING = _FORMS[2]
_PLURAL = re.compile(r'\b(?:nhung|cac|liet ke|ke|danh sach|tat ca|toan bo)\b')
_ELSE = re.compile(r'\b(?:dinh dang|dung luong|kich thuoc|loai|kieu|duoi file|bao nhieu|may|khi nao|bao gio|o dau|vi sao|tai sao|the nao de|lam sao|cach|ai|khong|chua co|toi da|toi thieu)\b')
_ANY = re.compile(r'(?:(?:kem theo|dinh kem|di kem|trong tai lieu|tai lieu|bao cao|lien quan|nay|do|day|cua|trong) ?)*')
_KINDS = dict(excel='xls', word='doc', pdf='pdf', csv='csv', zip='zip', powerpoint='ppt', slide='ppt')


@dataclass(frozen=True)
class _File:
    name: str
    label: str   # What the document says it is, '' when only a sentence mentions it.
    said: str    # That sentence as far as the name.
    note: str    # "(12 trang)" right behind it.
    row: str     # Everything else its row of a table says.
    above: tuple  # The headings it stands under, the nearest one last.
    hit: object
    line: str


def _start(segment, opening):
    """Where a name begins within the words in front of its ending. opening: nothing but a bullet, a colon or a cell stands before them."""
    words = segment.split(' ')
    coded = next((index for index, word in enumerate(words) if '_' in word), None)
    marks = [index for index, word in enumerate(words[:-1]) if fold(word) in (_LEADING if coded is None else _JOINING) and (coded is None or index < coded)]
    if marks:
        return marks[-1] + 1
    return 0 if opening and len(words) <= 8 else len(words) - 1 if coded is None else coded


def named_files(hits):
    """Every file the passages name, in reading order, each once for every place that names it."""
    found, inner = {}, [(section.label, text) for section, text in inner_sections(hits)]
    for hit in hits:
        path = _path(hit)
        for line in hit.content.splitlines()[1 if path else 0:]:
            cells = [cell.partition(': ')[::2] if ': ' in cell else ('', cell) for cell in line.split(' | ')] if ' | ' in line else []
            end = 0
            for match in _ENDING.finditer(line):
                begin = max([end, *(one.end() for one in _BREAK.finditer(line, end, match.start()))])
                begin += len(line[begin:match.end()]) - len(line[begin:match.end()].lstrip())
                before, words = line[end:begin], line[begin:match.end()].split(' ')
                first = _start(' '.join(words), not before.strip() or before.rstrip()[-1:] in ':|•-–—')
                name = ' '.join(words[first:])
                if cells:
                    others = [value for _, value in cells if name not in value]
                    label = said = next((value for value in others if re.search(r'[^\W\d_]{2}', value)), '')
                    row = ' '.join(others)
                else:
                    said = _HEAD.sub('', re.split(r'[.;](?=\s)|\)', before)[-1] + ' '.join(words[:first]))
                    said, row = _TAIL.sub('', said.strip(' ,:–-')).strip(' ,:–-'), ''
                    label = said if not first and before.rstrip()[-1:] in ':–-—' and ':' not in said else ''
                end = match.end()
                note = re.match(r'\s*\(([^()]{2,60})\)', line[end:])
                above = (*path, *(label_ for label_, text in inner if line in text.value and any(one is hit for _, _, one, _ in text.spans)))
                if len(name) > name.rfind('.') > 0:
                    found.setdefault((hit.document_id, name.casefold(), line), _File(name, label, said, note[1] if note else '', row, above, hit, line.strip()))
    return list(found.values())


def _asked(question, hits):
    """(the topic of the files as typed, '' for all; the passages in question), None when no file is asked for."""
    scope, rest = scoped_hits(question, hits, document_reference(section_text(question)))
    said = _Words(re.sub(r'\s+', ' ', question).strip(' ?.!'))
    text = said.folded
    if not re.search(rf'\b(?:{_FILE}|{_PAPER})\b', text) or _ELSE.search(text):
        return None
    match = next((match for form in _FORMS if (match := form.fullmatch(text))), None)
    if not match or match.re is _LISTING and not _PLURAL.search(text):
        return None
    if not match['topic'].strip() or _ANY.fullmatch(match['topic'].strip()):
        return ('', scope) if re.search(rf'\b{_FILE}\b', text) or _PLURAL.search(text) else None  # "Tên báo cáo là gì" is the title of the document.
    topic = said.cut(*match.span('topic'))
    topic = Wording(question, hits).trimmed(' '.join(word for word in topic.split() if fold(word) in rest.split() or fold(word) in ('report', 'reports', 'bao', 'cao')), _AROUND)
    return ('' if _ANY.fullmatch(fold(topic)) else topic), scope


def _words(text):
    """"PhuLuc01_BangGia.xlsx" is made of "phu luc 01 bang gia"."""
    text = re.sub(r'(?<=[a-zà-ỹ])(?=[A-ZĐ])|(?<=[^\W\d_])(?=\d)|(?<=\d)(?=[^\W\d_])|[_.<>()-]', ' ', text)
    return {re.sub(r'(?<=[a-z]{3})s$', '', word) for word in fold(text).split()}


async def _about(grounded, command, topic, files, foreign, several):
    """(the files a topic is about, whether that is certain): by their names and labels, the heading above them, the meaning of either."""
    wanted = _words(topic) - {'file', 'cua', 've', 'cac', 'nhung', 'cho'}
    if kind := next((_KINDS[word] for word in wanted if word in _KINDS), None):
        files, wanted = [file for file in files if file.name.rpartition('.')[2].casefold().startswith(kind)], wanted - _KINDS.keys()
    if wanted <= {'report', 'bao', 'cao'}:
        return [file for file in files if wanted & _words(file.name)] or files if wanted else files, True
    for said in (lambda file: _words(f'{file.label} {file.name}'), lambda file: _words(f'{file.said} {file.note} {file.row} {file.name}'),
                 *(lambda file, depth=depth: _words(caption(file.above[-depth])) if len(file.above) >= depth else set() for depth in (1, 2))):
        if found := [file for file in files if wanted <= said(file)]:
            named = {file.name.casefold() for file in found}
            return [file for file in files if file.name.casefold() in named], True
    # In other words, or in another language: what each is called, then the heading above them.
    called = {id(file): {one for one in (file.label, file.note, re.sub(r'^[A-Za-z]*\d*_', '', file.name.rpartition('.')[0]).replace('_', ' ')) if 0 < len(one.split()) <= 9} for file in files}
    under = {id(file): {_CALLED_FILES.sub('', caption(label)) for label in file.above} for file in files}
    topics = list(dict.fromkeys((topic, _WHAT_IT_HOLDS.sub('', topic))))
    for said, known in ((under, True), (called, True), *(((under, False), (called, False)) if several else ((called, False), (under, False)))) if foreign else ((called, False),):
        candidates = list(dict.fromkeys(one for file in files for one in sorted(said[id(file)])))
        if meant := set(await _meant(grounded, command, topics, candidates, known, near=not known)):
            named = {file.name.casefold() for file in files if said[id(file)] & meant}
            return [file for file in files if file.name.casefold() in named], True
    return (await _closest(grounded, command, topic, files, called) if foreign else []), False


async def _closest(grounded, command, topic, files, called):
    """The one file that comes nearest to the topic. Compared by file, "Raw survey answers" and "Survey Answers" do not compete."""
    names = list(dict.fromkeys(one for file in files for one in sorted(called[id(file)])))
    english = await in_english(grounded, command, topic) if 0 < len(names) <= 90 else ''
    vectors = await _compared(grounded, command, [topic, english, *names]) if english else None
    if not vectors:
        return []
    near = {name: (cosine(vectors[0], vector) + cosine(vectors[1], vector)) / 2 for name, vector in zip(names, vectors[2:])}
    scores = {}
    for file in files:
        scores[file.name.casefold()] = max(scores.get(file.name.casefold(), 0), *(near[one] for one in called[id(file)]), 0)
    best, *others = sorted(scores, key=scores.get, reverse=True)
    sure = scores[best] >= _ALIKE[len(scores) > _LONG] and (not others or scores[best] - scores[others[0]] >= _AHEAD)
    return [file for file in files if file.name.casefold() == best] if sure else []


def _noted(text, foreign):
    """What stands in brackets behind a name: "nine workbooks" are 9 file Excel."""
    if counted := foreign and _NOTE.fullmatch(text):
        return f'{_COUNTED.get(counted[1].casefold(), counted[1])} {_UNITS[counted[2].casefold()]}'
    return _quoted(text)


async def file_answer(grounded, command, question, hits):
    """[(hit, text, quotes)] with the names of the files a question asks for, None when it asks for none or the document has none."""
    asked = _asked(question, hits)
    if not asked:
        return None
    topic, hits = asked
    others, rows, unknown = other_documents(hits), [], []
    for document in dict.fromkeys(hit.document_id for hit in hits):
        every = files = named_files([hit for hit in hits if hit.document_id == document])
        foreign, sure = bool(files) and files[0].hit.external_document_id in others, True
        if topic and files:
            files, sure = await _about(grounded, command, topic, files, foreign, bool(_PLURAL.search(fold(question))))
        rows += _told(files, foreign, '' if sure else f'Tài liệu không ghi rõ file nào là “{_quoted(topic)}”. File gần nghĩa nhất')
        if not files and len({file.name.casefold() for file in every}) <= _FEW:
            unknown += _told(every, foreign, f'Tài liệu không ghi rõ file nào là “{_quoted(topic)}”. Các file có trong tài liệu')
    # A model asked for the file of the invoices takes the one that comes next to them.
    return rows or (unknown if len(unknown) == 1 and re.search(rf'\b{_FILE}\b', fold(question)) else None) or None


def _told(files, foreign, lead):
    """[(hit, text, quotes)]: the files as a list, with what the document says each of them is."""
    places = {}
    for file in files:
        places.setdefault(file.name.casefold(), []).append(file)
    if not places or len(places) > _MOST:
        return []
    lines, quotes = [], []
    for same in places.values():
        label, note = (next((getattr(file, part) for file in same if getattr(file, part)), '') for part in ('label', 'note'))
        label = label or ('' if foreign else next((file.said for file in same if file.said), ''))
        label = label if len(label) <= 90 else ''
        label = (known_name(label) or label) if foreign else label
        lines.append(f"- {f'{_quoted(label[:1].upper() + label[1:])}: ' if label else ''}{same[0].name}{f' ({_noted(note, foreign)})' if note else ''}")
        quotes += [EvidenceQuote(file.hit, file.line) for file in same[:2]]
    above = {file.above[-1] for file in files if file.above}
    lead = lead or (f'Tên file ghi ở “{_quoted(above.pop())}”' if len(above) == 1 else 'Tên file ghi trong tài liệu')
    if gaps := dict.fromkeys(gap for same in places.values() for gap in re.findall(r'<[^<>]{1,30}>', same[0].name)):
        lines.append(f"(Chỗ {', '.join(gaps)} được thay bằng tên riêng của từng file.)")
    unique = list({(quote.hit.chunk_id, quote.quote): quote for quote in quotes}.values())
    return [(unique[0].hit, f'{lead}:\n' + '\n'.join(lines), unique[:28])]


async def files_in_vietnamese(grounded, command, sections):
    """What the files are in Vietnamese, with the words of the document behind it. A line whose name was changed stays as it was."""
    before = [section['text'].splitlines() for section in sections]
    usage = await sections_in_vietnamese(grounded, command, sections)
    for section, lines in zip(sections, before):
        told = section['text'].splitlines()
        for index, (line, said) in enumerate(zip(lines, told)):
            name = next((match[0] for match in _ENDING.finditer(line)), '')
            label, now = line.partition(': ')[0].removeprefix('- '), said.partition(': ')[0]
            if name and (name not in said or said.count(': ') != line.count(': ')):
                told[index], now = line, line.partition(': ')[0]
            if name and ': ' in line and now == f'- {label}' and '“' not in label and not is_vietnamese_prose(label):
                told[index] = f'- “{label}”{line[len(now):]}'  # Quoted as it is, or the language check takes the line away.
            elif name and ': ' in line and label != now.removeprefix('- ') and '“' not in now and not is_vietnamese_prose(label):
                told[index] = f'{now} (“{label}”){said[len(now):]}'
        section['text'] = '\n'.join(told)
    return usage


def invented_file(hits, text):
    """An answer names a file that stands in no document: a name put into Vietnamese is no name."""
    source = '\n'.join(hit.content for hit in hits).casefold()
    return any(match[0].casefold() not in source for match in _ENDING.finditer(text) if re.search(r'[^\W_]', match[0].rpartition('.')[0]))
