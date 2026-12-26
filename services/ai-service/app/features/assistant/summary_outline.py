"""The parts a summary is made of: the document's lines in reading order, under the headings they belong to."""
from collections import Counter
from dataclasses import dataclass, replace
from itertools import groupby
import re

from app.core.vietnamese_policy import fold, mostly_vietnamese, vietnamese_word
from app.features.assistant.grounded_reader import safe_text
from app.features.assistant.settled_cases import heading

_SPLIT_CHARS = 320    # A shorter part without headings is one idea already.
_SECTION_CHARS = 1400  # One section of the document is only cut when it is long.
_LETTERS = re.compile(r'[^\W\d_]+')
# "À-Ỹ" is not a range of capitals: "á" and "đ" lie in it as well.
CAPITAL = 'A-Z' + ''.join(letter for letter in map(chr, (*range(0xC0, 0x250), *range(0x1EA0, 0x1EFA))) if letter.isupper())
_SKIPPED = re.compile(r'^(?:muc luc|record of changes|table of contents|contents|lich su (?:sua doi|thay doi|phien ban|chinh sua)|bang theo doi (?:sua doi|thay doi)|'
                      r'(?:danh muc )?tai lieu tham khao|references?|bibliography|further reading|acknowledge?ments?|loi cam on|chu thich|xem them|lien ket ngoai|external links|see also|danh muc (?:hinh|bang|tu viet tat).*)$')
_NUMBERING = re.compile(r'^\s*(?:(?:điều|chương|phần|mục|khoản|chapter|section|part|article|appendix|phụ lục)\s+(?:\d+(?:\.\d+)*|[IVXLC]+|[A-Z])\b|'
                        r'\d+(?:\.\d+)*(?=[.):\s-])|[IVXLC]+(?=[.):])|[a-zA-Z](?=[.)]))[\s.):–-]*', re.I)
_CONTENTS = frozenset(('table of contents', 'contents', 'muc luc'))
_CONTENTS_LINE = re.compile(r'(?:\.\s?){5,}\s*\d+\s*$')
_ITEM = re.compile(r'^(?:[a-zđ]\)|\d{1,2}[.)]|[-•*+–])\s+', re.I)


@dataclass(frozen=True)
class Row:
    hit: object
    path: tuple
    text: str         # What the model reads.
    source: str = ''  # The line of the document, for the citation.
    lead: str = ''    # What opens the list this line is an item of: "Các khoản chi không được trừ:".


def heading_text(name):
    """"Điều 4. Chi trả" → "Chi trả"; "ĐIỀU KIỆN BẢO ĐẢM" → "Điều kiện bảo đảm"."""
    text = name.strip(' .:;-–#*=')
    while (match := _NUMBERING.match(text)) and match.end():
        text = text[match.end():].strip(' .:;-–')
    if text.isupper() and len(text) > 5:
        text = text.casefold()
    return text[:1].upper() + text[1:]


def native(name):
    """Written in Vietnamese, not an English heading that happens to pass as a list of terms."""
    found = _LETTERS.findall(name)
    return bool(found) and mostly_vietnamese(name) and sum(map(vietnamese_word, found)) * 2 > len(found) and (
        any(fold(word) != word.casefold() for word in found) or all(map(vietnamese_word, found)))


def as_named(name):
    """An English heading or row name inside a Vietnamese sentence is quoted: “Deployment and Recovery Test”. "BNI Connect" stands as it is."""
    return f'“{name}”' if '“' not in name and not native(name) and re.search(r'(?<=\s)[a-z]{2,}', name) else name


def _repeated(before, text):
    """How much of a passage only repeats the end of the one before it."""
    return next((size for size in range(min(len(before), len(text), 400), 7, -1) if before.endswith(text[:size])), 0)


def _depth(name):
    match = re.match(r'\s*(\d+(?:\.\d+)*)', name)
    return match[1].count('.') + 1 if match else 1


def _real_path(path, before):
    """The header row of a table ("# | Item | Effort") may have been read as a heading: what follows belongs to the section before it."""
    cut = next((index for index in reversed(range(len(path))) if ' | ' in path[index]), None)
    if cut is None:
        return path
    below = path[cut + 1:]
    while below and before and _depth(before[-1]) >= _depth(below[0]) and before[-1][:1].isdigit():
        before = before[:-1]
    return before + below


def document_rows(hits):
    rows, before, last, section = [], '', None, ()
    for hit in hits:
        title, path = (hit.title or '').strip(), tuple(name.strip() for name in heading(hit).split(' › '))
        path = section = _real_path(path[1:] if len(path) > 1 or path[0] == title else (), section)
        text = safe_text(hit.content)
        lines = text[_repeated(before, text) if path == last else 0:].splitlines()
        before, last = text, path
        if any(_SKIPPED.match(fold(heading_text(name))) for name in path):
            continue
        listing = False
        for line in map(str.strip, lines):
            listing = fold(line.casefold()) in _CONTENTS or listing and bool(re.search(r'\s\d{1,3}$', line))
            if line and not listing and not _CONTENTS_LINE.search(line):
                rows.append(Row(hit, path, line, line))
    return _without_repeats(_with_leads(_with_printed_headings(_unwrapped(_plain(_without_column_names(rows))))))


def _without_column_names(rows):
    """Each row of a table repeats the names of its columns: the line that only lists them says nothing by itself."""
    result, below, path = [], set(), None
    for row in reversed(rows):
        cells = [cell.partition(': ')[::2] for cell in row.text.split(' | ')]
        if row.path != path:
            below, path = set(), row.path
        if len(cells) > 1 and any(value for _, value in cells):
            below = {part.strip() for name, _ in cells for part in (name, *name.split(' / '))}
        elif len(cells) > 1 and below and all(name.strip() in below for name, _ in cells):
            continue
        result.append(row)
    return result[::-1]


_COVER = re.compile(r'[–—-]\s?.{3,60}\b(?:19|20)\d\d\s*[–—-]')  # "– Ho Chi Minh City, September 2026 –".


def _plain(rows):
    """Without the date of the cover; of a name given in two languages ("Project Name: …", "Vietnamese: …") the one the reader understands."""
    result = []
    for row in rows:
        if _COVER.fullmatch(row.text):
            continue
        ours, last = re.match(r'(?:Vietnamese|(?:Tên )?tiếng Việt)(?: name| title)?\s*:\s*(?=\S)', row.text, re.I), result[-1] if result else None
        if ours and last and last.path == row.path and (named := re.match(r'(?:[•*-]\s*)?([^:|]{3,40}):\s*\S', last.text)) and not native(last.text.split(':', 1)[1]):
            result[-1] = replace(row, text=f'{named[1]}: {row.text[ours.end():]}')
        else:
            result.append(row)
    return result


def _unwrapped(rows):
    """A plain text broken at a fixed width: its lines are pieces of sentences, put together again."""
    prose = [row.text for row in rows if not is_table(row) and len(row.text) > 40]
    if len(prose) < 12 or sum(text[-1] not in '.:;!?' for text in prose) < .5 * len(prose):
        return rows
    width = sorted(map(len, prose))[int(.9 * (len(prose) - 1))]
    if width > 100:
        return rows
    result = []
    for row in rows:
        last = result[-1] if result else None
        if (last and last.hit is row.hit and last.path == row.path and not is_table(row) and not is_table(last) and not _ITEM.match(row.text) and last.text[-1] not in '.:;!?'
                and (row.text[0].islower() or len(last.source.rsplit('\n', 1)[-1]) >= .8 * width)):
            result[-1] = replace(last, text=f'{last.text} {row.text}', source=f'{last.source}\n{row.source}')
        else:
            result.append(row)
    return result


def _masked(text):
    return re.sub(r'\d+', '0', ' '.join(text.casefold().split()))


def _with_printed_headings(rows):
    """Headings a plain text or a PDF only shows by their place: a short line of its own above a paragraph."""
    def marked(index):
        return bool(re.fullmatch(r'==+[^=].*==+', rows[index].text))

    def numbered(index):
        # "5.7 Runtime Benchmark" is a heading whatever stands above it; in a table of contents the next line is one as well.
        shaped = rf'\d{{1,2}}(?:\.\d{{1,2}})+\.?\s+[{CAPITAL}][^|]{{2,68}}(?<![.,:;!?])'
        return bool(re.fullmatch(shaped, rows[index].text)) and ': ' not in rows[index].text and index + 1 < len(rows) and not re.fullmatch(shaped, rows[index + 1].text)

    def printed(index):
        text = rows[index].text
        return marked(index) or numbered(index) or (3 < len(text) <= 70 and re.match(rf'(?:\d+(?:\.\d+)+\.?\s+)?[{CAPITAL}]', text) and text[-1] not in '.,:;!?|'
                and ' | ' not in text and ': ' not in text and not _ITEM.match(text) and len(text.split()) <= 16
                and index + 1 < len(rows) and len(rows[index + 1].text) >= 60
                and (index == 0 or marked(index - 1) or rows[index - 1].text[-1] in '.!?;)' or is_table(rows[index - 1]) or rows[index - 1].path != rows[index].path))
    found = [index for index in range(len(rows)) if printed(index)]
    shapes = Counter(_masked(rows[index].text) for index in found)
    found = {index for index in found if marked(index) or shapes[_masked(rows[index].text)] < 4}  # "Trạm 1", "Trạm 2", …: records, not sections.
    if not found:
        return rows
    result, name, path = [], (), None
    for index, row in enumerate(rows):
        if row.path != path:
            name, path = (), row.path
        if index in found:
            name = (row.text.strip('= '),)
        elif not name or not _SKIPPED.match(fold(heading_text(name[0]))):
            result.append(replace(row, path=row.path + name))
    return result


_BANNED = re.compile(r'\bcấm\b|\bkhông được\b|\bprohibited\b|\bforbidden\b', re.I)


def _with_leads(rows):
    """An item means nothing, or the opposite, without the line that opens its list."""
    result, ban, lead, path = [], '', '', None
    for row in rows:
        if row.path != path:
            name, path, lead = heading_text(row.path[-1]) if row.path else '', row.path, ''
            ban = name if _BANNED.search(name) else ''
        opening = ' – '.join(filter(None, (ban, lead)))
        if row.text.endswith(':'):
            lead = clipped(_ITEM.sub('', row.text).rstrip(': '), 110)
            result.append(replace(row, lead=ban) if ban else row)
            continue
        if lead and not _ITEM.match(row.text):
            lead, opening = '', ban
        result.append(replace(row, lead=opening) if opening else row)
    return result


def clipped(text, limit):
    return text if len(text) <= limit else text[:limit].rsplit(' ', 1)[0].rstrip(' ,;(') + '…'


def _without_repeats(rows):
    """A log or a sentence printed in every section says once what it has to say.

    "Ngày 24/7: xưởng số 2 mở 10 giờ" 200 times is read as one example and the number of lines like it.
    """
    def masked_names(sentence):
        # "Trạm trưởng là Đoàn Gia Khôi." and "Trạm trưởng là Hồ Minh Trâm." have one shape, as two figures do.
        return _masked(re.sub(rf'(?<=\s)[{CAPITAL}]\w*(?:\s+[{CAPITAL}]\w*)*', '0', _ITEM.sub('', sentence)))

    def shape(sentence):
        masked = masked_names(sentence).split()
        return ' '.join(masked[:3]) if '0' in ''.join(masked[:3]) and len(masked) > 3 else ' '.join(masked)
    pieces = [(row, [row.text] if is_table(row) else re.split(r'(?<=[.!?])\s+', row.text)) for row in rows]
    count, first = Counter(), {}
    for _, parts in pieces:
        for piece in parts:
            if len(piece) > 25 or len(parts) == 1 or '0' in shape(piece):
                known, own = first.setdefault(shape(piece), set(_masked(piece).split())), set(_masked(piece).split())
                # "In December 2019, …" and "In May 2020, …" begin alike and say different things.
                count[shape(piece)] += len(known & own) >= .4 * min(len(known), len(own))
    places, length, variants = {}, Counter(), {}
    for row, parts in pieces:
        for piece in parts:
            places.setdefault(shape(piece), {}).setdefault(row.path, piece)
            length[shape(piece)] += len(piece)
            variants.setdefault(shape(piece), []).append(masked_names(piece))

    def everywhere(key):
        """Printed under every heading: a page header, a standing reminder, the entries of a log.

        Sentences that only begin alike say different things. Entries that are nearly all of the document are what it is about.
        """
        found = list(places[key].values())
        if len(found) < 4 or len(set(map(masked_names, found))) >= .5 * len(found):
            return False
        return len(set(found)) < .5 * len(found) or length[key] < .8 * sum(length.values())
    standing = {key for key in places if everywhere(key)}
    # A handful of lines that all read differently ("Hình 1: …", "Hình 2: …") is no log.
    logs = {key for key in places if count[key] >= 4 and '0' in key and (len(variants[key]) >= 8 or len(set(variants[key])) < len(variants[key]))}
    seen, result = Counter(), []
    for row, parts in pieces:
        kept, told = [], 0
        for piece in parts:
            key = shape(piece)
            seen[key] += 1
            # "Phạt tiền từ 1.000.000 đồng đến 2.000.000 đồng đối với:" opens a list of its own each time.
            if is_table(row) or piece.endswith(':'):
                kept.append(piece)
                continue
            if key in standing:
                continue
            if key in logs:
                if seen[key] > 1 or len(piece) <= 25:
                    continue
                if re.search(r'\d', piece) and told != count[key]:
                    piece, told = f'{count[key]} {_LOG}: {piece}', count[key]
            elif count[key] >= 4 and '0' not in key and seen[key] > 1:
                continue
            kept.append(piece)
        if kept:
            result.append(replace(row, text=' '.join(kept)))
    return result


_LOG = 'dòng ghi cùng dạng, ví dụ'


def is_log(row):
    return _LOG in row.text


def log_example(row):
    """("210 dòng ghi cùng dạng, ví dụ: ", its first line)."""
    at = row.text.index(_LOG) + len(_LOG) + 2
    return row.text[:at], row.text[at:]


def size(rows):
    return sum(len(row.text) + 1 for row in rows)


_TABLE_CHARS = 500  # However long it is, a table becomes one sentence.


def _weight(rows):
    return sum(min(size(group), _TABLE_CHARS) if table else size(group) for table, group in ((table, list(group)) for table, group in groupby(rows, key=is_table)))


def _divided(rows):
    """The parts one level below: by the first headings that differ, else two halves."""
    for depth in range(1, 8):
        groups = [list(group) for _, group in groupby(rows, key=lambda row: row.path[:depth])]
        if len(groups) > 1:
            return groups
    cuts = [index for index in range(1, len(rows)) if not (is_table(rows[index]) and is_table(rows[index - 1]))]
    if not cuts:
        return [rows]
    index = min(cuts, key=lambda index: abs(_weight(rows[:index]) - _weight(rows[index:])))
    return [rows[:index], rows[index:]]


def document_parts(rows, wanted):
    """At most `wanted` parts of comparable size that follow the headings of the document."""
    parts, average, whole = [rows], _weight(rows) / wanted, _common(rows)
    while True:
        sizes = [_weight(part) if len(part) > 1 and not all(map(is_table, part)) else 0 for part in parts]
        index = max(range(len(parts)), key=sizes.__getitem__)
        headed = len({row.path for row in parts[index]}) > 1
        enough = 1.6 * average if len(parts) >= wanted or not headed else 0
        if sizes[index] <= max(enough, 0 if headed else _SECTION_CHARS if _common(parts[index]) != whole else _SPLIT_CHARS):
            break
        parts[index:index + 1] = _divided(parts[index])
    while len(parts) > wanted:
        def cost(i):
            near = parts[i][-1].path[:1] == parts[i + 1][0].path[:1]
            return (_weight(parts[i]) + _weight(parts[i + 1])) * (1 if near else 1.5)
        index = min(range(len(parts) - 1), key=cost)
        parts[index:index + 2] = [parts[index] + parts[index + 1]]
    return parts


def _common(part):
    depth, first = 0, part[0].path
    while depth < len(first) and all(row.path[:depth + 1] == first[:depth + 1] for row in part):
        depth += 1
    return first[:depth]


def section_names(part, parts=()):
    """The headings of a part, one level below what all its lines share; without those another part has as well."""
    common = _common(part)
    paths = list(dict.fromkeys(row.path[:len(common) + 1] for row in part if len(row.path) > len(common))) or ([common] if common else [])
    others = [row.path for other in parts if other is not part for row in other]
    names = [heading_text(path[-1]) for path in paths if not any(other[:len(path)] == path for other in others)]
    return [name for name in names if len(name) >= 3]


def shared_heading(part):
    common = _common(part)
    return heading_text(common[-1]) if common else ''


def part_label(part, parts):
    """The heading itself names a part better than a model does, when it belongs to this part alone."""
    common = _common(part)
    if not common or sum(any(row.path[:len(common)] == common for row in other) for other in parts) > 1:
        return None
    name = heading_text(common[-1])
    return name if 4 <= len(name) <= 70 and native(name) else None


# ---- text that is short enough already ----
_FIELD = re.compile(r'([^:|]{1,40}): ([^|]+)')


_COUNTER = re.compile(r'(?:#|stt|tt|no\.?|số thứ tự)', re.I)


def _fields(row):
    found = [(match[1].strip(), match[2].strip()) for part in row.text.split(' | ') if (match := _FIELD.fullmatch(part.strip()))]
    return found[1:] if len(found) > 2 and _COUNTER.fullmatch(found[0][0]) else found


def tables(rows):
    """The table rows of a part, one list for each table: rows that begin with the same column belong together."""
    return [list(group) for _, group in groupby(filter(is_table, rows), key=lambda row: (row.path, (_fields(row) or [('', '')])[0][0]))]


def table_cells(rows):
    """[[(column, value), …] for each row]; [] when the rows do not belong to one table."""
    cells = [row for row in map(_fields, rows) if len(row) >= 2]
    if not cells:
        plain = [[cell.strip() for cell in row.text.split(' | ')] for row in rows]
        if len(plain) >= 3 and len({len(row) for row in plain}) == 1 and all(plain[0]):
            cells = [list(zip(plain[0], row)) for row in plain[1:]]  # The first row names the columns.
    return cells if len(cells) >= 2 and len({row[0][0] for row in cells}) == 1 else []


TICKS = frozenset('x ✓ ✔ ☑ ●'.split())


def ticked(cells):
    """[(row, the columns ticked in it)] of a table that only holds ticks: "Load testing: System"; [] for any other table."""
    values = [value.casefold() for row in cells for _, value in row[1:]]
    if not any(value in TICKS for value in values) or not all(value in TICKS or value in ('', '-', '–', '[trống]') for value in values):
        return []
    return [(row[0][1], [name.split(' / ')[-1] for name, value in row[1:] if value.casefold() in TICKS]) for row in cells]


def table_statement(cells):
    """What a table says, by its own cells: every value of a small one, else what it lists. Columns without a Vietnamese name are not named."""
    if not cells:
        return ''
    key, columns = cells[0][0][0], list(dict.fromkeys(name for row in cells for name, _ in row[1:]))
    if not native(key):
        key = f'“{key}”'
    named = [name for name in columns if native(name)]
    lower = lambda text: text if text[:2].isupper() else text[:1].lower() + text[1:]
    if len(columns) == 1 and len(cells) <= 6 and named and all(as_named(row[1][1]) == row[1][1] for row in cells):
        text = f'{columns[0]} theo {lower(key)}: ' + '; '.join(f'{as_named(row[0][1])} – {row[1][1]}' for row in cells)
        if len(text) <= 280:
            return text + '.'
    if 2 <= len(columns) <= 3 and len(named) == len(columns) and len(cells) <= 6 and all(
            [name for name, _ in row[1:]] == columns and all(native(value) or not re.search(r'[^\W\d_]{4}', value) for _, value in row[1:]) for row in cells):
        text = f'{key[:1].upper()}{key[1:]} ({" / ".join(map(lower, columns))}): ' + '; '.join(f'{as_named(row[0][1])} – {" / ".join(value for _, value in row[1:])}' for row in cells)
        if len(text) <= 280:
            return text + '.'
    # Who does what, before a table of long texts is only named: "Vai trò theo người thực hiện: …".
    for name in named if 1 < len(cells) <= 6 and len(columns) > 1 else ():
        values = [next((value for column, value in row[1:] if column == name), '') for row in cells]
        if all(values) and len(set(values)) > 1 and all(native(value) and len(value) <= 40 for value in values):
            text = f'{name[:1].upper()}{name[1:]} theo {lower(key)}: ' + '; '.join(f'{as_named(row[0][1])} – {value}' for row, value in zip(cells, values))
            others = [lower(column) for column in named if column != name][:4]
            text += f'. Bảng còn cho biết {", ".join(others)}' if others else ''
            if len(text) <= 260:
                return text + '.'
    names, listed = list(dict.fromkeys(as_named(row[0][1]) for row in cells)), []
    while len(listed) < min(6, len(names)) and len('; '.join((*listed, names[len(listed)]))) <= 110:
        listed.append(names[len(listed)])
    # "(1; 2; 3)": the numbers of the rows tell nothing.
    shown = f' ({"; ".join(listed)}{"…" if len(names) > len(listed) else ""})' if any(re.search(r'[^\W\d_]{2}', name) for name in listed) else ''
    more = len(columns) > min(5, len(named))
    return f'Bảng {lower(key)} có {len(cells)} dòng{shown}{f", cho biết {", ".join(map(lower, named[:5]))}" if named else ""}{"…" if named and more else "."}'


def is_table(row):
    return ' | ' in row.text


@dataclass(frozen=True)
class Unit:
    """What one source number stands for: a line, or a whole list with the line that opens it."""
    rows: tuple
    text: str


def units(rows, limit=900):
    result, group, lead = [], [], None

    def close():
        if group:
            opened = group[0].text.endswith(':')
            items = [_ITEM.sub('', row.text).rstrip(' ;') for row in (group[1:] if opened else group)]
            opening = (f'{group[0].lead} – ' if group[0].lead else '') + _ITEM.sub('', group[0].text) if opened else f'{lead}:' if lead else ''
            result.append(Unit(tuple(group), f'{opening} {"; ".join(items)}'.strip() if lead or opened else group[0].text))
            group.clear()
    for row in rows:
        opens = row.text.endswith(':')
        if opens or not row.lead or is_table(row) or not group or size(group) + len(row.text) > limit or group[-1].path != row.path or (
                row.lead != lead and not (group[-1].text.endswith(':') and len(group) == 1)):
            close()
        lead = row.lead
        group.append(row)
    close()
    return result


def list_statement(rows, limit=300):
    """"Những hành vi bị cấm: …; …; …": a list of what is not allowed in its own words, as many items as fit."""
    text = f'{rows[0].lead}: '
    for index, row in enumerate(rows):
        item = clipped(re.split(r'(?<=[.;])\s', _ITEM.sub('', row.text))[0].rstrip(' ;.'), 110)
        item = item if item[:2].isupper() else item[:1].lower() + item[1:]
        if index and len(text) + len(item) > limit:
            return text.rstrip(' ;…') + '…'
        text += item + '; '
    text = text.rstrip(' ;')
    return text if text.endswith('…') else text + '.'


def own_statement(rows, limit=230):
    """A part this short cannot be summarised further: its own words, lists joined into one sentence. '' when it is longer."""
    if not rows or any(map(is_table, rows)):
        return ''
    text = ''
    for row in rows:
        item = _ITEM.sub('', row.text).strip()
        if _ITEM.match(row.text) and text and text[-1] not in '.!?':
            text = f'{text.rstrip(";, ")}{" " if text.endswith(":") else "; "}{item if item[:2].isupper() else item[:1].lower() + item[1:]}'
        else:
            text = f'{text} {item}'.strip()
    return text if 20 <= len(text) <= limit and native(text) and not text.endswith(':') else ''
