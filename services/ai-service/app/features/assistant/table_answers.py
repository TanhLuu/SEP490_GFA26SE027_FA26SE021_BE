"""What a table answers once its rows are compared: "dịch vụ nào có nhiều ca kiểm thử nhất", "LT-01 và LT-03 khác nhau thế nào".

A small model takes the row "Total" for the largest service, calls 250 and 1,000 equal and adds up what the document never did.
Here the server compares, places side by side or adds the figures itself, and says in which table they stand.
"""
from dataclasses import dataclass, field
from datetime import date
from decimal import Decimal
import re

from app.core.errors import ErrorCode, ExecutionError
from app.core.vietnamese_policy import fold
from app.features.assistant.document_lists import _quotes
from app.features.assistant.document_summary import known_name
from app.features.assistant.numbered_sections import caption
from app.features.assistant.translated_topics import (
    _DEFINED, Asked, Wording, _count_answer, _figure_answer, _lines, _meant, _parts, _plain, _quoted, _tables, asked_for, in_english)
from app.features.assistant.grounded_reader import _compared as _vectors
from app.features.execution.embeddings import cosine
from app.features.execution.output_validation import evidence_numbers

_HIGH = 'nhiều|cao|lớn|to|đắt|mắc|tốn kém|tốn tiền|tốn|dài|lâu|nặng|rộng|đông khách|đông|sâu|xa|muộn|trễ|mới|chậm|mạnh|nóng|ấm'
_LOW = 'ít|thấp|nhỏ|bé|rẻ|tiết kiệm|ngắn|nhanh|nhẹ|hẹp|vắng khách|vắng|gần|sớm|cũ|yếu|lạnh|mát'
# What such a word compares when the question names no measure of its own, the first that a table has.
_COMPARES = {'price': 'đắt|mắc|tốn kém|tốn tiền|tốn|rẻ|tiết kiệm', 'length': 'dài|ngắn|xa|gần|sâu', 'time': 'dài|ngắn|lâu|nhanh|chậm', 'moment': 'muộn|trễ|sớm|mới|cũ',
             'heat': 'nóng|ấm|lạnh|mát', 'people': 'đông khách|đông|vắng khách|vắng', 'weight': 'nặng|nhẹ', 'area': 'rộng|hẹp'}
_NAMED = {'price': r'gia|phi|chi phi|kinh phi|tien|luong|cuoc|cuoc phi|prices?|fees?|costs?|rates?|charges?|budget|salary|premium', 'people': r'nguoi|khach|si so|suc chua|people|participants?|attendees?|visitors?|visits?|guests?|capacity|luot(?: \w+)?',
          'time': r'thoi gian|thoi luong|duration|lead time|(?:waiting|response|running|travel) time', 'length': r'chieu dai|do dai|quang duong|khoang cach|do sau|length|distance|depth', 'weight': r'can nang|khoi luong|trong luong|weight',
          'area': r'dien tich|be rong|chieu rong|area|width', 'moment': r'(?!)', 'heat': r'nhiet do|temperature'}
_MONEY = re.compile(r'(?:\d\s*(?:d|dong|vnd|usd|eur|gbp|nghin|trieu|ty)\b|\b(?:usd|eur|gbp|vnd)\b|[$€£₫])')
_SPEED = re.compile(r'/\s?(?:s|giay|gio|h|sec|second|hour)\b|\bper (?:second|hour)\b|\b(?:speed|toc do|cong suat)\b')
_BEGINS, _ENDS_AT = re.compile(r'\b(?:bat dau|khoi (?:hanh|cong)|mo cua|start|begins?|opens?|opening|departure|tu)\b'), re.compile(r'\b(?:ket thuc|hoan thanh|xong|dong cua|end|finish|completed?|completion|clos(?:es?|ing)|arrival|den)\b')
_SUPERLATIVE = re.compile(rf'(?<!\w)(?P<how>{_HIGH}|{_LOW})(?P<what>(?: \w+){{0,6}}?) nhất(?!\w)')
_WHICH = re.compile(r'(?<!\w)(?P<noun>(?:\w+ ){1,4})nào(?!\w)')
_ASKING = frozenset('có được là với số lượng bị mức tổng của trong ở thì và hãy cho tôi mình em biết hỏi ai gì bao nhiêu mấy nào cái con chiếc vậy thế ạ nhỉ đang đã sẽ mà theo tài liệu bảng này '
                    'nhất đó đạt chiếm mất tên nêu kể cần phải nằm thuộc về trên các những tất cả mọi toàn bộ xem đâu nơi chỗ loại bên khi lúc nên'.split())
# "Khoa nào chờ lâu nhất", "thiết bị nào giao muộn nhất": a verb that leaves the measure to the word behind it.
_DOING = frozenset('chờ đợi chạy đi giao nhận bắt đầu kết thúc khởi hành mở đóng cửa diễn ra kéo dài làm học sử dụng dùng hoàn thành xong nộp trả bán mua chi thu gửi thuê đến khách giá phí tiền thời gian kém'.split())
_WHOLE = re.compile(r'(?<!\w)(?:(?:thiết|chuẩn|dự|trang) bị|(?:mã|doanh|dân|chỉ|hệ|sĩ|tỉ|tỷ|điểm|tham) số|số (?:liệu|hiệu|dư)|(?:nhân|đại|quy) mô|con người|cái tên|bên (?:mua|bán|thuê|giao|nhận)|theo dõi|chỗ (?:ngồi|đậu|ở|để xe))(?!\w)')
_TOTAL = re.compile(r'(?:grand |sub)?totals?|sum|overall|tong(?: cong| so| ket)?|cong|toan bo|all|average|mean|median|trung binh', re.I)
_NO_SUM = re.compile(r'don gia|\bgia\b|price|rate|%|ty le|trung binh|average|median|p9\d|tuoi|diem|\bage\b|score|nam\b|year|version|phien ban|req/s|\bper\b|time|thoi gian')
_QUANTITY = re.compile(r'\b(?:so luong|khoi luong|trong luong|san luong|quantity|volume|weight|output|yield)\b')
_SERIAL = re.compile(r'stt|tt|no|so tt|#|')
_FREE = re.compile(r'\b(?:mien phi|free|khong mat phi|khong thu)\b')
_SCALE = {'nghin': 3, 'ngan': 3, 'k': 3, 'thousand': 3, 'trieu': 6, 'tr': 6, 'million': 6, 'ty': 9, 'ti': 9, 'billion': 9}
_UNITS = {unit: (kind, Decimal(size)) for kind, sizes in dict(
    time={'.001': 'ms', '1': 'giay s sec secs second seconds', '60': 'phut min mins minute minutes', '3600': 'gio h hour hours hr hrs tieng', '86400': 'ngay day days', '604800': 'tuan week weeks', '2592000': 'thang month months', '31536000': 'nam year years'},
    size={'1': 'kb', '1024': 'mb', '1048576': 'gb', '1073741824': 'tb'}, weight={'1': 'g gam gram grams', '1000': 'kg kgs', '1000000': 'tan tons tonnes'},
    length={'.001': 'mm', '.01': 'cm', '1': 'm met metre metres meter meters', '1000': 'km'}, area={'1': 'm2 sqm', '10000': 'ha hecta hectares'}).items() for size, units in sizes.items() for unit in units.split()}
_NUMBER = re.compile(r'\d+(?:[.,]\d+)*')
_OTHER_THING = .5
_SAME_DUTY = .73  # Measured on 57 tasks of five made-up teams: nothing that nobody does comes this near and .07 ahead of the next.
_PAIRED, _APART = .64, .05  # How alike both sides of a comparison and their rows are, and how far ahead of any other two rows.
_DATE, _CLOCK = re.compile(r'(\d{1,2})[/-](\d{1,2})[/-](\d{4})'), re.compile(r'(\d{1,2})(?::| ?h ?| gio ?)(\d{2})?(?: ?(am|pm|sang|chieu|toi))?')
_SPAN = re.compile(r'(\d+) ?(ngay|days?|gio|hours?|h|phut|minutes?) (?:va |and )?(\d+) ?(gio|hours?|phut|minutes?|giay|seconds?)')

_JOIN = r'(?:và|với|so với|cùng|hay|hoặc)'
_DIFFERENT = r'(?:(?:có )?(?:gì |điểm gì |điểm nào |chỗ nào )?(?:khác|giống)(?: nhau| biệt| gì| với| ở| như| thế| nào| chỗ| điểm| sao| ra| không| là| vậy| ạ| hay)*)'
_MORE = rf'(?:có |được |tốn |mất |là |thì |bị )*(?P<how>{_HIGH}|{_LOW})(?P<what>(?: \w+){{0,5}}?) hơn'
_COMPARING = tuple(re.compile(pattern) for pattern in (
    rf'(?:hãy |cho tôi |giúp tôi )*(?:so sánh|đối chiếu|phân biệt)(?: giữa| sự khác nhau giữa| sự khác nhau của)? (?P<one>.+?) {_JOIN} (?P<other>.+?)(?: (?:trong|theo|ở) (?:tài liệu|bảng).*)?',
    rf'(?P<one>.+?) {_JOIN} (?P<other>.+?) {_DIFFERENT}',
    rf'(?:sự |điểm |chỗ |những điểm )(?:khác|giống)(?: nhau| biệt)?(?: giữa| của)? (?P<one>.+?) {_JOIN} (?P<other>.+?)(?: (?:là|ở) .*)?',
    r'(?P<one>.+?) (?:khác|giống)(?: gì| nhau| biệt)?(?: so)?(?: với)? (?P<other>.+?)(?: (?:như |ở )?(?:thế nào|chỗ nào|điểm nào|không))?',
    rf'(?:giữa )?(?P<one>.+?) {_JOIN} (?P<other>.+?)(?: thì)? (?:(?:cái|bên|\w+) nào |ai )?{_MORE}(?: \w+)*',
    rf'(?:có phải )?(?P<one>.+?) {_MORE} (?:so với |hay )?(?P<other>.+?)(?P<asks> (?:không|phải không|đúng không|chứ|à|hả))?'))


@dataclass
class _Table:
    part: object
    rows: tuple  # [(start, line, {column: value})] without the total.
    totals: tuple
    figures: dict = field(default_factory=dict)  # {column: (what it measures, [(row, amount)])} of the columns that can be compared.
    lasting: tuple = ()  # (how the days between two dates are found, [(row, days)]) of a table with a start and an end.

    def amounts(self, column):
        return self.lasting[1] if self.lasting and column == self.lasting[0] else self.figures[column][1]

    def value(self, row, column):
        """What the cell says; "51 ngày, từ 01/12/2027 đến 20/01/2028" for the days between two dates."""
        if not self.lasting or column != self.lasting[0]:
            return _quoted(row[2][column])
        first, last = _DATE.findall(' '.join(row[2].values()))[:2]
        return f"{next(days for owner, days in self.lasting[1] if owner is row)} ngày, từ {'/'.join(first)} đến {'/'.join(last)}"

    def headings(self):
        return [caption(self.part.section.label), *map(caption, self.part.section.above[::-1])]


def _all_tables(hits):
    """Every table once, with the smallest part of the document it stands in."""
    found, parts = {}, _parts(hits)
    for part in sorted(parts, key=lambda part: len(part.text.value)):
        for table in _tables(part):
            rows = [row for row in table if len(row[2]) > 1]
            total = [row for row in rows if _TOTAL.fullmatch(fold(next(iter(row[2].values()), '')))]
            plain = [row for row in rows if row not in total]
            if len(plain) > 1:
                found.setdefault((plain[0][1], plain[-1][1]), _Table(part, tuple(plain), tuple(total)))
    order = {id(part): index for index, part in enumerate(parts)}
    for table in found.values():
        for column in table.rows[0][2]:
            amounts = [(row, amount) for row in table.rows if (amount := _amount(row[2].get(column, ''), column))]
            kinds = {kind for _, (kind, amount) in amounts if amount}
            if len(amounts) >= max(2, .6 * len(table.rows)) and len(kinds) <= 1 and not _SERIAL.fullmatch(fold(column)):
                kind = 'price' if all(_MONEY.search(_plain(row[2][column].casefold())) for row, (_, amount) in amounts if amount) else next(iter(kinds), 'number')
                table.figures[column] = kind, [(row, amount) for row, (_, amount) in amounts]
        table.lasting = _lasting(table)
    return sorted(found.values(), key=lambda table: order[id(table.part)])


def _lasting(table):
    """A plan gives the first and the last day of a stage and not how long it takes: both days are counted."""
    days = []
    for row in table.rows:
        given = [match for match in _DATE.finditer(' '.join(row[2].values()))]
        if len(given) != 2:
            return ()
        first, last = (_amount(match[0], '') for match in given)
        if not first or not last or last[1] < first[1]:
            return ()
        days.append((row, int(last[1] - first[1]) + 1))
    columns = [column for column in table.rows[0][2] if _DATE.search(table.rows[0][2][column])]
    if len(columns) == 2 and not (_BEGINS.search(_plain(columns[0].casefold())) and _ENDS_AT.search(_plain(columns[1].casefold()))):
        return ()  # "Ngày sinh | Ngày vào làm".
    return ' đến '.join(columns), days


def _amount(value, column):
    """(what it measures, how much) of one cell, None for text, a range or several figures."""
    text = _plain(value.casefold()).strip()
    if day := _DATE.fullmatch(text):
        try:
            return 'moment', Decimal(date(int(day[3]), int(day[2]), int(day[1])).toordinal())
        except ValueError:
            return None
    if (clock := _CLOCK.fullmatch(text)) and (clock[2] or clock[3]):
        return 'moment', Decimal(int(clock[1]) % 12 * 60 + 720 if clock[3] in ('pm', 'chieu', 'toi') else int(clock[1]) * 60) + int(clock[2] or 0)
    if span := _SPAN.fullmatch(text):  # "6 giờ 30 phút".
        return 'time', int(span[1]) * _UNITS[span[2]][1] + int(span[3]) * _UNITS[span[4]][1]
    if _FREE.search(text) and not _NUMBER.search(text):
        return 'number', Decimal(0)
    figures = _NUMBER.findall(re.sub(r'(?<=[a-z])[23]\b', '', text))
    if len(figures) != 1 or re.search(r'\d\s*[:/–-]\s*\d', text) or len(text.split()) > 6:
        return None
    amount = (-1 if re.match(r'[-−–]\s?\d', text) else 1) * Decimal(next(iter(evidence_numbers(figures[0])))) if figures[0].count('.') + figures[0].count(',') < 2 or evidence_numbers(figures[0]) != {figures[0]} else None
    if amount is None:
        return None
    around = re.findall(r'[a-z]+[23]?', re.sub(r'\d[\d.,]*(?![a-z])', ' ', text))
    for word in around:
        amount *= 10 ** _SCALE.get(word, 0)
    for word in (*around, *re.findall(r'[a-z]+[23]?', _plain(' '.join(re.findall(r'\(([^()]*)\)', column)).casefold()))) if '/' not in text else ():
        if word in _UNITS:
            return _UNITS[word][0], amount * _UNITS[word][1]
    return 'number', amount


def _content(text):
    """The words that say something, a word of two syllables kept whole: "thiết bị" is no "bị"."""
    return [word for part in _WHOLE.sub(lambda match: match[0].replace(' ', '_'), text).split() if part not in _ASKING for word in part.split('_')]


def _said(text):
    return set(re.findall(r'[^\W_]+', fold(text)))


def _foreign(names):
    text = ' '.join(names)
    return _plain(text) == text


async def _alike(grounded, command, topic, names, near=True, known=False):
    """The names of columns, rows or headings a topic means: by its words, by the dictionaries or by its meaning."""
    names = list(dict.fromkeys(name for name in names if name))
    said = _said(topic)
    if not said or not names:
        return []
    return ([name for name in names if fold(name) == fold(topic)] or [name for name in names if said <= _said(re.sub(r'\([^)]*\)', ' ', name))]
            or await _meant(grounded, command, [topic], names, known=known, near=near and _foreign(names)))


async def _about(grounded, command, words, options):
    """Those of the tables whose headings are about these words: "sửa bến" in "Tổng kinh phí sửa bến"."""
    names = [name for table, _ in options for name in (*table.headings(), *table.rows[0][2])]
    said = _said(' '.join(words))
    found = {name for name in names if len(said & _said(name)) * 2 > len(said)} or set(await _alike(grounded, command, ' '.join(words), names))
    for size in range(len(words) - 1, (len(words) - 1) // 2, -1):  # "Mua thiết bị" are the "Equipment Purchases", "thiết bị" is the "Equipment".
        for start in range(len(words) - size + 1):
            found = found or set(await _alike(grounded, command, ' '.join(words[start:start + size]), names, known=True))
    return [(table, column) for table, column in options if found & {*table.headings(), *table.rows[0][2]}]


async def _columns(grounded, command, what, tables):
    """[(table, column)] of what a question measures: "kinh phí sửa bến" is the column "Kinh phí" of the table about "sửa bến"."""
    every = [(table, column) for table in tables for column in table.figures]
    names = [column for _, column in every]
    for size in range(len(what), 0, -1):
        found = await _alike(grounded, command, ' '.join(what[:size]), names, known=True)
        if options := [(table, column) for table, column in every if column in found]:
            # "Tổng kinh phí mua xe" is not what the table about "sửa bến" adds up.
            return await _about(grounded, command, what[size:], options) if size < len(what) else options
    found = await _alike(grounded, command, ' '.join(what), names)
    return [(table, column) for table, column in every if column in found]


def _of_kind(how, what, tables):
    """[(table, column)]: the one column of each table that a word such as "đắt", "lâu" or "sớm" compares."""
    kinds, options = [kind for kind, words in _COMPARES.items() if re.fullmatch(words, how)], []
    if what and {fold(word) for word in what} <= {'nguoi', 'khach'}:
        kinds = ['people']  # "Phòng nào chứa được nhiều người nhất".
    for table in tables:
        for kind in kinds:
            found = [column for column, (measures, _) in table.figures.items() if measures == kind or re.fullmatch(rf'(?:.* )?(?:{_NAMED[kind]})(?: .*)?', fold(column)) and measures in ('number', kind)]
            for side in (_BEGINS, _ENDS_AT):
                if len(found) > 1 and side.search(fold(' '.join(what))):
                    found = [column for column in found if side.search(fold(column))]
            if len(found) == 1:
                options.append((table, found[0]))
            if not found and kind == 'time' and table.lasting:
                options.append((table, table.lasting[0]))
            if found:
                break
        if not kinds and len(table.figures) == 1:
            options.append((table, next(iter(table.figures))))
    return options


async def _measured(grounded, command, how, what, tables, around=()):
    """[(table, column)] a comparison is about: named by the question, or the only one its word can compare."""
    kinds = {kind for kind, words in _COMPARES.items() if re.fullmatch(words, how)}
    options = [(table, column) for table, column in (await _columns(grounded, command, what, tables) if what else []) if not kinds or table.figures[column][0] in kinds | {'number'}]  # "Đi lâu nhất" is no "Ngày đi".
    if what and not options and re.fullmatch('nhiều|ít', how):  # "Kho nào chứa nhiều hàng nhất": how much of what the table is about.
        options = [(table, column) for table in tables for column in table.figures if _QUANTITY.search(_plain(column.casefold())) and any(_said(' '.join(what)) <= _said(name) for name in (*table.headings(), *table.rows[0][2]))]
        options = options if len({id(table) for table, _ in options}) == len(options) else []
    if what and not options and (foreign := [(table, column) for table in tables for column in table.figures if _foreign([column, *table.headings()])]):
        # "Thu được nhiều mật nhất": "mật" alone may be anything, "most honey collected" is the column "Honey".
        words = set(re.findall(r'[^\W_]+', _stem(await in_english(grounded, command, ' '.join((*around, how, *what, 'nhất'))))))
        options = [(table, column) for table, column in foreign if (name := set(re.findall(r'[^\W_]+', _stem(re.sub(r'\([^)]*\)', ' ', column))))) and name <= words]
        options = options if len({id(table) for table, _ in options}) == len(options) else []
    if what and not options:  # "Nhiều người nhất" of the cells "4 người", "12 người".
        options = [(table, column) for table in tables for column, (_, amounts) in table.figures.items() if all(_said(' '.join(what)) <= _said(row[2][column]) for row, amount in amounts if amount)]
        options = options if len({id(table) for table, _ in options}) == len(options) else []
    # "Khoa nào chờ lâu nhất": the verb is no measure. "Phòng nào có trần cao nhất" stays open.
    return options or (_of_kind(how, what, tables) if set(what) <= _DOING | {'người', 'khách'} else [])


def _high(how, table, column):
    high = bool(re.fullmatch(_HIGH, how))
    return not high if how in ('nhanh', 'chậm') and _SPEED.search(_plain(column.casefold())) else high


def _row_name(row):
    """What a row is called: its first cell that is no serial number."""
    return next((value for value in row[2].values() if re.search(r'[^\W\d_]', value)), next(iter(row[2].values()), ''))


def _called(row):
    name = _row_name(row)
    values = list(row[2].values())
    behind = next((value for value in values[values.index(name) + 1:] if re.search(r'[^\W\d_]{2}', value)), '') if name in values else ''
    # "A1" is a code: what it is called stands in the next cell.
    known = behind if behind and re.fullmatch(r'(?=\S*\d)[\w./-]{1,8}', name) and len(behind.split()) <= 8 and not re.search(r'\d', behind) else known_name(name)
    if known == behind and known:
        return f'“{_quoted(name)}” ({_quoted(known)})'
    return f'“{_quoted(name)}”' + (f' ({known[:1].lower() + known[1:]})' if known and fold(known) != fold(name) else '')


def _place(table, column=''):
    if table.lasting and column == table.lasting[0]:
        return f'tính cả ngày đầu và ngày cuối theo bảng ở “{_quoted(table.part.section.label)}”'
    return (f'cột “{_quoted(column)}” của ' if column else '') + f'bảng ở “{_quoted(table.part.section.label)}”'


def _row_quotes(table, rows):
    return [quote for start, line, _ in rows for quote in _quotes(table.part.text, start, start + len(line))][:28]


async def _rows_called(grounded, command, words, options, whole=True):
    """(those options whose rows are what the last of these words name, the words in front of it): "tuyến" of the column "Tuyến"."""
    labels = list(dict.fromkeys(name for table, _ in options for name in (next(iter(table.rows[0][2])), table.headings()[0], next((column for column, value in table.rows[0][2].items() if value == _row_name(table.rows[0])), ''))))

    def those(found):
        return [(table, column) for table, column in options if {next(iter(table.rows[0][2])), table.headings()[0]} & set(found) or any(name in found and table.rows[0][2].get(name) == _row_name(table.rows[0]) for name in found)]
    for near in (False, True):
        for size in range(len(words), 0, -1) if not near else (len(words),) if whole and words else ():
            if found := those(await _alike(grounded, command, ' '.join(words[-size:]), labels, known=not near)):
                return found, words[:-size]
    return [], words


def what_said(noun, hits):
    """No sentence of the document ranks such a thing itself: "Công ty Sao Mai là khách hàng mua nhiều nhất"."""
    return not any(f" {fold(' '.join(noun))} " in f' {fold(line)} ' and re.search(r'(?<!\w)(?:nhất|hàng đầu)(?!\w)', line) for hit in hits for line in hit.content.splitlines()[1:])


async def _refused(grounded, command, noun, options):
    """"Khách hàng nào đi nhiều nhất" of a table of routes: rows of another kind are no answer."""
    labels = list(dict.fromkeys(name for table, _ in options for name in (next(iter(table.rows[0][2])), *table.headings()[:1])))
    vectors = await _vectors(grounded, command, [' '.join(noun), *labels])
    if vectors and max(cosine(vectors[0], vector) for vector in vectors[1:]) < _OTHER_THING:
        raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)


async def _extreme(grounded, command, wording, question, tables):
    """"Dịch vụ nào có nhiều ca kiểm thử nhất": the row, never the total, in each table that counts it."""
    text, place = wording.text, []
    if len(re.findall(r'(?<!\w)(?:ai|gì|nào|đâu|mấy|bao nhiêu|bao lâu|bao giờ|thế nào|(?<!vì )(?<!tại )sao)(?!\w)', text)) > 1 and re.search(r'(?<!\w)(?:và|rồi|thì)(?!\w)', text):
        return None  # "Khóa nào rẻ nhất và ai dạy khóa đó" asks for more than the row.
    if lead := re.match(r'\s*(?:trong|ở|tại|theo|với|xét)\s+([^,]+),', question.casefold()):
        if (said := ' '.join(re.findall(r'\d+(?:[.,/]\d+)*|[^\W_]+', lead[0]))) and text.startswith(said + ' '):
            text, place = text[len(said) + 1:], _content(said)
    found = _SUPERLATIVE.search(text)
    if not found or re.search(r'(?<!\w)(?:ít|nhiều|sớm|muộn|chậm|cao|thấp) nhất (?:là )?(?:\d|bao|mấy)', text) and not _WHICH.search(text) and re.search(r'(?<!\w)(?:phải|cần|được|nên|tối)(?!\w)', text[:found.start()]):
        return None  # "Phải đóng ít nhất bao nhiêu" asks for a bound.
    how, what, before, after = found['how'], _content(found['what']), text[:found.start()], text[found.end():]
    which = _WHICH.search(before) or _WHICH.search(after)
    noun = _content(which['noun']) if which else []
    if which:
        before, after = (part.replace(which[0], ' ') for part in (before, after))
    before = [word for word in _content(before) if word not in noun or which.string is text[:found.start()]]
    options = await _measured(grounded, command, how, what or [word for word in before if word not in noun], tables, before if what else ())
    if noun and options:
        measured = options
        options, left = await _rows_called(grounded, command, noun, options)
        place = place or left
        if not options and what_said(noun, wording.hits):
            await _refused(grounded, command, noun, measured)
    elif not which and not what and not options and before:  # "Tuyến dài nhất là gì": what stands in front names the rows.
        options, left = await _rows_called(grounded, command, before, _of_kind(how, [], tables))
        options = [] if left and not set(left) <= _DOING else options
    place = place or _content(after)
    if place and options:
        options = await _about(grounded, command, place, options) if not set(place) <= _DOING | {'tài', 'liệu'} else options
    if not options or len(options) > 4 or len({id(table) for table, _ in options}) < len(options):
        return None
    lines, quotes = [], []
    for table, column in options:
        amounts = table.amounts(column)
        best = (max if _high(how, table, column) else min)(amount for _, amount in amounts)
        rows = [row for row, amount in amounts if amount == best]
        if len(rows) > 4 or len(rows) == len(amounts):
            return None
        lines.append((table, column, ' và '.join(map(_called, rows)), table.value(rows[0], column)))
        quotes += _row_quotes(table, rows)
    lead = f'{how[:1].upper()}{how[1:]} nhất'
    if len(lines) == 1:
        table, column, names, value = lines[0]
        said = f'{lead} là {names}: {value} ({_place(table, column)}).'
    else:
        said = f'{lead} theo từng bảng:\n' + '\n'.join(f'- Bảng ở “{_quoted(table.part.section.label)}”: {names}, {value}' + (f' (cột “{_quoted(column)}”)' if column in table.figures else '') for table, column, names, value in lines)
    return [(quotes[0].hit, said, quotes)] if quotes else None


_DUTIES = re.compile(r'\b(?:responsibilit\w+|dut(?:y|ies)|tasks?|(?:job )?description|work|nhiem vu|trach nhiem|cong viec|phan cong|phu trach|noi dung cong viec)\b')
_DOES = re.compile(r'(?:cho (?:tôi|mình|em) hỏi |vậy |thế |còn )?(?:ai|những ai|người nào|bạn nào|thành viên nào) (?P<work>(?!là (?!người )|tên |có |ở |cũng |không |chưa |bị )(?:là người |sẽ |đã |được |phải |chịu trách nhiệm |phụ trách |đảm nhận |thực hiện |làm |viết |chạy |lo |quản lý |xây dựng )*(?:phần |việc |các |về )*(?P<what>.+?))(?: (?:vậy|thế|ạ|nhỉ))*')


async def _doers(grounded, command, wording, tables):
    """"Ai làm integration test": the people whose row says so, and nobody whose row does not."""
    match = _DOES.fullmatch(wording.text)
    if not match or len(match['what'].split()) > 8:
        return None
    wanted = [set(re.findall(r'[^\W_]+', _stem(match['what'])))]
    for table in tables:
        column = next((column for column in table.rows[0][2] if _DUTIES.search(_plain(column.casefold())) and sum(len(row[2].get(column, '').split()) > 3 for row in table.rows) * 2 > len(table.rows)), None)
        if not column or next(iter(table.rows[0][2])) == column:
            continue
        if _foreign([row[2][column] for row in table.rows if column in row[2]]) and not match['what'].isascii() and len(wanted) < 2 and (english := await in_english(grounded, command, match['what'])):
            wanted.append(set(re.findall(r'[^\W_]+', _stem(english))))
        rows = [row for row in table.rows if any(words and words <= set(re.findall(r'[^\W_]+', _stem(row[2].get(column, '')))) for words in wanted)]
        if not rows and _foreign([row[2][column] for row in table.rows if column in row[2]]):
            scores = await duties_alike(grounded, command, re.sub(r'^(?:(?:là người|sẽ|đã|được|phải|chịu trách nhiệm|phụ trách|đảm nhận|thực hiện|lo) )+', '', match['work']), [row[2].get(column, '') for row in table.rows])
            best = sorted(scores, reverse=True)
            rows = [table.rows[scores.index(best[0])]] if best and best[0] >= _SAME_DUTY and best[0] - best[1] >= _APART + .02 else []
        if 0 < len(rows) < len(table.rows):
            quotes = _row_quotes(table, rows)
            named = ' và '.join(f'“{_quoted(_row_name(row))}”' for row in rows)
            return [(quotes[0].hit, f'Theo bảng ở “{_quoted(table.part.section.label)}”, người làm việc này là {named}.\n' + '\n'.join(f'- {line}' for _, line, _ in rows), quotes)] if quotes else None
    return None


async def duties_alike(grounded, command, work, cells):
    """How near the work asked about comes to what each cell lists, in Vietnamese and in English together: "viết bản tin" and "writes the newsletter".

    Either alone is misled, by the translation ("news article") or by the other language. [] when it cannot be told.
    """
    duties = [(index, duty) for index, cell in enumerate(cells) for duty in re.split(r'[,;]\s+', cell) if re.search(r'[^\W\d_]{2}', duty)]
    if not duties or not (english := await in_english(grounded, command, work)):
        return []
    vectors = await _vectors(grounded, command, [work, english, *(duty for _, duty in duties)])
    if not vectors:
        return []
    alike = [(index, (cosine(vectors[0], vector) + cosine(vectors[1], vector)) / 2) for (index, _), vector in zip(duties, vectors[2:])]
    return [max((score for at, score in alike if at == index), default=0) for index in range(len(cells))]


def _stem(text):
    return re.sub(r'(?<=[a-z]{3})(?:ing|s)\b', '', _plain(text.casefold()))


def _pick(side, table):
    """The one row a side of a comparison names: "vé đi Sơn La" is the row "Hà Nội – Sơn La"."""
    names, said = {}, _said(side)
    for row in table.rows:
        names.setdefault(_row_name(row), []).append(row)
    exact = [row for row in table.rows if any(value and fold(value) == fold(side) for value in row[2].values())]
    if len(exact) == 1:
        return exact[0]
    words = {name: _said(name) for name in names}
    # What the words of a side say about the rows; "vé đi" says nothing about any of them.
    telling = said & set().union(*words.values()) - _said(' '.join(table.rows[0][2]))
    found = [name for name in names if telling and telling <= words[name]]
    if len(found) == 1 and len(telling) * 2 >= len(said - _said(next(iter(table.rows[0][2])))):
        return names[found[0]][0] if len(names[found[0]]) == 1 else None
    return None


async def _picked(grounded, command, sides, table):
    """Both rows of a comparison. "Khám cơ bản và khám toàn diện": which is which is surer for the two together than for each alone."""
    rows = [_pick(side, table) for side in sides]
    names = [_row_name(row) for row in table.rows]
    if all(rows) or len(names) > 40 or len(set(names)) < len(names) or not _foreign(names):
        return rows
    vectors = await _vectors(grounded, command, [*sides, *names])
    if vectors is None:
        return rows
    alike = [[cosine(vectors[side], vector) for vector in vectors[2:]] for side in (0, 1)]
    pairs = sorted(((alike[0][one] + alike[1][other], one, other) for one in range(len(names)) for other in range(len(names))
                    if one != other and all(row is None or row is table.rows[at] for row, at in zip(rows, (one, other)))), reverse=True)
    if not pairs or min(alike[0][pairs[0][1]], alike[1][pairs[0][2]]) < _PAIRED or len(pairs) > 1 and pairs[0][0] - pairs[1][0] < _APART:
        return rows
    return [table.rows[at] for at in pairs[0][1:]]


def _side_by_side(table, first, second):
    """Both rows with the columns that differ, then what is the same."""
    columns = [column for column in first[2] if column in second[2]]
    name = next((column for column in columns if first[2][column] == _row_name(first)), columns[0])
    differ = [column for column in columns if first[2][column] != second[2][column] and column != name]
    same = [column for column in columns if column not in differ and column != name and first[2][column].strip()]
    lines = [f'Theo bảng ở “{_quoted(table.part.section.label)}”:', *(f"- {' | '.join(f'{column}: {row[2][column] or chr(8211)}' for column in (name, *differ))}" for row in (first, second))]
    return '\n'.join([*lines, *([f"Giống nhau ở {', '.join(f'“{_quoted(column)}”' for column in same)}."] if same else [])])


def _verdict(how, asks, sides, values, high, place):
    """sides: how both are called; values: [(shown, amount)]."""
    if values[0][1] == values[1][1]:
        return f"{'Không, hai' if asks else 'Hai'} bên bằng nhau: {values[0][0]} ({place})."
    first = (values[0][1] > values[1][1]) == high
    (better, worse), (more, less) = (sides, values) if first else (sides[::-1], values[::-1])
    said = f'{more[0]}, so với {less[0]} của {worse} ({place}).'
    return f"{'Đúng' if first else 'Không'}, {better} {how} hơn: {said}" if asks else f'{how[:1].upper()}{how[1:]} hơn là {better}: {said}'


async def _compared(grounded, command, wording, tables, hits):
    """"LT-01 và LT-03 khác nhau thế nào", "Mộc Châu hay Mai Châu rẻ hơn"."""
    text = wording.bare()
    match = next((match for form in _COMPARING if (match := form.fullmatch(text))), None)
    if not match:
        return None
    one, other = (re.sub(r'^(?:giữa|của|các|những) ', '', match[side]).strip() for side in ('one', 'other'))
    how = match['how'] if 'how' in match.re.groupindex else ''
    found = []
    for table in tables:
        rows = await _picked(grounded, command, (one, other), table)
        if all(rows) and rows[0] is not rows[1]:
            found.append((table, rows))
    if how:
        what, asks = _content(match['what']), 'asks' in match.re.groupindex and bool(match['asks'])
        for table, column in await _measured(grounded, command, how, what, [table for table, _ in found]) if found else ():
            rows, amounts = next(rows for owner, rows in found if owner is table), dict((row[0], amount) for row, amount in table.amounts(column))
            if all(row[0] in amounts for row in rows):
                said = _verdict(how, asks, [_called(row) for row in rows], [(table.value(row, column), amounts[row[0]]) for row in rows], _high(how, table, column), _place(table, column))
                quotes = _row_quotes(table, rows)
                return [(quotes[0].hit, said, quotes)] if quotes else None
        return await _counted_sides(grounded, command, how, what, asks, (one, other), hits) if not found and what else None
    if 0 < len(found) <= 3:
        quotes = [quote for table, rows in found for quote in _row_quotes(table, rows)]
        return [(quotes[0].hit, '\n'.join(_side_by_side(table, *rows) for table, rows in found), quotes[:28])] if quotes else None
    if found:
        return None
    figures = [asked_for(f'{side} là gì', hits) for side in (one, other)]
    if all(figure and figure[0].kind == 'FIGURE' for figure in figures):  # "500 ms và 28 ms khác nhau thế nào".
        return [row for side, (asked, scope) in zip((one, other), figures) for row in _figure_answer(asked, scope, f'{side} là gì') or ()] or None
    return await _defined(grounded, command, (one, other), hits)


async def _counted_sides(grounded, command, how, what, asks, sides, hits):
    """"Unit test hay integration test có nhiều ca kiểm thử hơn": the figure each of the two parts states."""
    rows = [await _count_answer(grounded, command, Asked('COUNT', (' '.join(what),), (side,)), _parts(hits)) for side in sides]
    stated = [re.fullmatch(r'(“.+?”) ghi (\d[\d.,]*) .*', row[0][1]) if row and len(row) == 1 else None for row in rows]
    if not all(stated) or stated[0][1] == stated[1][1]:
        return None
    values = [(one[2], Decimal(next(iter(evidence_numbers(one[2]))))) for one in stated]
    quotes = [quote for row in rows for quote in row[0][2]]
    return [(quotes[0].hit, _verdict(how, asks, [f'mục {one[1]}' for one in stated], values, bool(re.fullmatch(_HIGH, how)), f"số {' '.join(what)}"), quotes[:28])]


async def _defined(grounded, command, sides, hits):
    """"Unit test và integration test khác nhau thế nào": what the document says about each, one below the other."""
    lines = {}
    for part in sorted(_parts(hits), key=lambda part: len(part.text.value)):
        for start, line in _lines(part):
            if ' | ' not in line and (match := _DEFINED.match(line)):
                lines.setdefault(match['label'], {}).setdefault(line, (part, start))
    single = {label: next(iter(found.items())) for label, found in lines.items() if len(found) == 1}
    chosen = []
    for side in sides:
        names = [name for name in single if fold(name) == fold(side)] or await _meant(grounded, command, [side], list(single), known=True)
        if len(names) != 1:
            return None
        chosen.append(single[names[0]])
    if chosen[0] == chosen[1]:
        return None
    quotes = [quote for line, (part, start) in chosen for quote in _quotes(part.text, start, start + len(line))]
    place = dict.fromkeys(f'“{_quoted(part.section.label)}”' for _, (part, _) in chosen)
    return [(quotes[0].hit, f"Tài liệu viết ở {' và '.join(place)}:\n" + '\n'.join(line for line, _ in chosen), quotes)] if quotes else None


async def _summed(grounded, command, wording, tables, hits):
    """"Tổng kinh phí là bao nhiêu": the total of the table, or its rows added up when it has none, and which of both it is."""
    match = re.fullmatch(r'(?:.*?(?<!\w))??tổng(?: cộng)?(?: số)?(?: có)?(?: bao nhiêu| mấy)?(?P<what>(?: \w+){1,9}?)(?P<every> (?:của |trong |ở )?(?:tất cả|cả|toàn bộ|các|mọi)(?: \w+)*?)?(?: (?:là|hết|bằng|khoảng|cộng|có|gồm))*(?: bao nhiêu(?: \w+)?| mấy)?', wording.bare())
    what = _content(match['what']) if match else []
    if not what or re.search(r'tổng (?:thư ký|giám đốc|kết|quan|hợp|biên tập|công ty|thống|đài|cục|bí thư)', wording.text):
        return None
    options = [(table, column) for table, column in await _columns(grounded, command, what, tables) if not _NO_SUM.search(_plain(column.casefold()))]
    if len(options) != 1:
        # "Tổng số ca kiểm thử của tất cả các loại": each part of the document has its own.
        rows = await _count_answer(grounded, command, Asked('COUNT', (' '.join(what),)), _parts(hits)) if match['every'] else None
        return rows and [(hit, text + ('\nTài liệu không ghi một con số chung cho tất cả các mục này.' if text.count('\n- ') > 1 else ''), quotes) for hit, text, quotes in rows]
    (table, column), = options
    if table.totals:
        rows = [row for row in table.totals if _NUMBER.search(row[2].get(column, ''))]
        if len(rows) != 1:
            return None
        said = f'Tổng ở {_place(table, column)} là {_quoted(rows[0][2][column])}.'
    else:
        rows, values = list(table.rows), [row[2].get(column, '') for row in table.rows]
        units = {re.sub(r'[\d.,\s]+', ' ', value).strip() for value in values}
        if not all(len(_NUMBER.findall(value)) == 1 for value in values) or len(units) != 1 or len(rows) > 25 or any(
                re.search(r'\b(?:tong|total)\b.*\d', fold(line)) for _, line in _lines(table.part)):
            return None  # "Tổng: 45 triệu" below the table: the document says it itself.
        total = f"{sum(Decimal(next(iter(evidence_numbers(_NUMBER.search(value)[0])))) for value in values):,f}"
        if not any(re.search(r'\d,\d{3}(?!\d)', value) for value in values):  # Written as the document writes its figures: "48,000" or "48.000".
            total = total.translate(str.maketrans(',.', '.,'))
        unit = units.pop()
        total = f'{unit} {total}' if unit and not values[0][:1].isdigit() else f'{total} {unit}'.strip()
        said = f'Tài liệu không ghi sẵn tổng này. Cộng {len(rows)} dòng ở {_place(table, column)} được {total}.'
    quotes = _row_quotes(table, rows)
    return [(quotes[0].hit, said, quotes)] if quotes else None


_WORTH = re.compile(r'\b(?:nhat|khac|giong|so sanh|doi chieu|phan biet|hon|tong)\b')


async def table_answer(grounded, command, question, hits):
    """[(hit, text, quotes)] of one document, None when no table settles the question for certain."""
    if not _WORTH.search(fold(question)) and not re.search(r'(?<!\w)(?:[Aa]i|(?:người|bạn|thành viên) nào)(?!\w)', question):
        return None
    wording = Wording(question, hits)
    if not wording.accented or not wording.hits:
        return None
    rows = []
    for document in dict.fromkeys(hit.document_id for hit in wording.hits):
        own = tuple(hit for hit in wording.hits if hit.document_id == document)
        tables = _all_tables(own)
        rows += (await _extreme(grounded, command, wording, question, tables) or await _doers(grounded, command, wording, tables) or await _compared(grounded, command, wording, tables, own)
                 or await _summed(grounded, command, wording, tables, own) or [])
    return rows if 0 < len(rows) <= 6 else None
