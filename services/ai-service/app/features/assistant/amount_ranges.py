"""Which table row or rule covers the amount a question names: "vốn dưới 5 tỷ", "trễ hơn 30 ngày", "gói hàng 500 g".

A small model copies the figures of the row next to the right one, so the server compares the amounts itself. The question
and the row are both read as a stretch of amounts, and a row is returned only when it alone meets the question.
"""
from functools import lru_cache
import math
import re
import unicodedata

from app.core.vietnamese_policy import fold
from app.features.assistant.assistant_dialogue import has_accents
from app.features.execution.output_validation import evidence_numbers

# How a question writes the unit, and how an English source does.
_WRITTEN = {
    'phút': ('phút', 'minutes?'), 'giờ': ('giờ|tiếng', 'hours?'), 'ngày': ('ngày', 'days?'), 'tuần': ('tuần', 'weeks?'),
    'tháng': ('tháng', 'months?'), 'năm': ('năm', 'years?'), 'lần': ('lần', 'times?'), 'độ': ('độ', 'degrees?'),
    'lít': ('lít', 'lit(?:re|er)s?'), 'mét': ('mét|m', 'met(?:re|er)s?'), 'km': ('km', 'kilomet(?:re|er)s?'),
    'gam': ('gam|g', 'grams?'), 'kg': ('kg|ký|kí', 'kilograms?'), 'tấn': ('tấn', 'tonnes?|tons?'),
    'đồng': ('đồng|vnđ|đ', 'vnd'), 'nghìn': ('nghìn|ngàn', 'thousand'), 'triệu': ('triệu', 'million'), 'tỷ': ('tỷ|tỉ', 'billion'),
    'người': ('người|nhân viên|lao động|nhân sự', 'people|persons?|employees'),
}
_PATTERNS = {unit: f'(?:{fold(own)}|{english})' for unit, (own, english) in _WRITTEN.items()}
_ANY_UNIT = rf"(?<![a-z])(?:{'|'.join(_PATTERNS.values())})(?![a-z])"
_NO_SUBJECT = '|'.join((*(own for own, _ in _WRITTEN.values()), 'phần trăm', 'bao nhiêu', 'mấy'))
_STRETCH_WORDS = frozenset('tu den toi duoi tren hon qua vuot tro len xuong di it nhieu nho lon nhat thieu da trong vong khong chua du duoc va '
                           'from to and up or more less fewer than below under above over at least most within between not no'.split())
UNIT_WORDS = frozenset(('ngày', 'giờ', 'phút', 'tháng', 'năm', 'tuần', 'mét', 'lần', 'độ', 'lít'))
# Units of one kind: "800 triệu" is below "5 tỷ", "2 tuần" lies between 8 and 15 days.
_KINDS = ({'phút': 1, 'giờ': 60}, {'ngày': 1, 'tuần': 7}, {'tháng': 1, 'năm': 12}, {'gam': 1, 'kg': 10 ** 3, 'tấn': 10 ** 6},
          {'mét': 1, 'km': 10 ** 3}, {'đồng': 1, 'nghìn': 10 ** 3, 'triệu': 10 ** 6, 'tỷ': 10 ** 9})

_FIGURE = r'(\d+(?:[.,]\d+)*)(?![\d/:])'  # Neither a date nor a clock time.
_NUMBER = r'(?<![\w/.,:-])' + _FIGURE
_BELOW = r'<(?!=)|duoi|(?:nho|it|thap|kem|nhe|ngan|som) hon|(?:chua|khong) (?:den|toi|du)|chua duoc|below|under|(?:less|fewer) than'
_AT_MOST = r'≤|<=|(?:khong|chua) (?:vuot )?(?:qua|hon)|toi da|trong(?: vong)?|up to|at most|(?:no|not) more than|within'
_AT_LEAST = r'≥|>=|it nhat|toi thieu|khong duoi|at least'
_ABOVE = r'>(?!=)|tren|hon|qua|vuot(?: qua)?|above|over|more than'
_SIDE = rf'(?:(?<!\w)(?:({_BELOW})|({_AT_MOST})|({_AT_LEAST})|({_ABOVE}))\s*)?'
_ONWARDS = r'(?:\s+dong)?\s+(?:(tro len|tro di|or more|and above|and over)|(tro xuong|or less|and below))'

_CLAUSE = re.compile(r'[,;.?!\d]')
_PAID = 'phi|gia|tien|cuoc|dong|nop|tra|no|thieu|thue|luong|phat'
_OTHER_NOUN = r'(?:cho|cua|voi|theo|khi|neu|thi|ma|va|doanh nghiep|cong ty|don vi|hoi vien|thanh vien)\b'  # "Mức phí cho công ty 6 tỷ".
_ANYONE = frozenset('doanh nghiep cong ty don vi hoi vien thanh to chuc co so nguoi khi neu thi voi cho cac moi'.split())  # The start of any rule.
_BETWEEN = 'la|cua (?:cong ty|doanh nghiep|don vi|ben) (?:toi|minh|em|chung toi|chung em)|phai|can|khoang|tam|hien|tai|dang|bang|tong|cong|(?:cua )?(?:toi|minh|em|anh|chi|chung toi|chung em)|nam nay|(?:moi|mot|hang) nam'


def unit_pattern(word):
    """How a source, folded, writes this unit. word: folded too."""
    return next((pattern for pattern in _PATTERNS.values() if re.fullmatch(pattern, word)), re.escape(word))


def _unit_at(text, place, accents):
    """The unit after a figure, or whatever word stands there."""
    match = re.compile(r'\s*(%|[^\W\d_]+(?:\s[^\W\d_]+)?)').match(text, place)
    for word in (match[1], match[1].split()[0]) if match else ():
        for unit, (own, _) in _WRITTEN.items():
            if re.fullmatch(_PATTERNS[unit], fold(word)):
                # "Kho K4 do ai phụ trách" has no "4 độ".
                return None if accents and re.fullmatch(fold(own), fold(word)) and not re.fullmatch(own, word) else unit
    return match and fold(match[1].split()[0])


def _value(raw):
    return float(next(iter(evidence_numbers(raw)), 'nan'))


def _bounded(amount, below, at_most, at_least, above, onwards=None, downwards=None):
    """A stretch is (lowest, highest, is the lowest in it, is the highest in it)."""
    if below or at_most or downwards:
        return -math.inf, amount, True, not below
    return (amount, math.inf, not above, True) if above or at_least or onwards else (amount, amount, True, True)


def _meet(first, second):
    low, high = max(first[0], second[0]), min(first[1], second[1])
    return low < high or low == high and all((side[0] < low or side[2]) and (low < side[1] or side[3]) for side in (first, second))


@lru_cache(maxsize=256)
def _asked(question):
    """The amounts the question speaks of: (stretch, unit, the folded words before it in its clause, those after it)."""
    text = unicodedata.normalize('NFC', question).casefold()
    plain, accents = fold(text), has_accents(question)
    text = text if len(plain) == len(text) else plain
    found, taken = [], []
    for match in re.finditer(rf'{_NUMBER}\s*([a-z%]+)?\s*(?:den|toi|-|–)\s*(duoi )?{_FIGURE}', plain):
        unit = _unit_at(text, match.end(), accents)
        if unit and (not match[2] or _unit_at(text, match.end(1), accents) == unit):
            low, high = sorted((_value(match[1]), _value(match[4])))
            found.append(((low, high, True, not match[3]), unit, _CLAUSE.split(plain[:match.start()])[-1], plain[match.end():]))
            taken.append(match.span())
    for match in re.finditer(_SIDE + _NUMBER, plain):
        unit, before = _unit_at(text, match.end(), accents), plain[:match.start()]
        if (not unit or any(start <= match.start(5) < end for start, end in taken)
                or re.search(r'(?<!\w)(?:thu|dieu|khoan|muc|so)\s*$', before) or unit not in UNIT_WORDS and re.search(r'(?<!\w)phong\s*$', before)
                or unit in {'tháng', 'năm'} and re.search(r'(?<!\w)(?:ngay|thang)\s*$', before)
                or re.fullmatch(r'(?:19|20)\d\d', match[5]) and re.search(r'(?<!\w)nam\s*$', before)):
            continue  # "Phòng 302" (but "thuê phòng 3 giờ"), "ngày 15 tháng 3", "năm 2027": a name or a date, not an amount.
        onwards = re.compile(r'\s*[a-z%]+' + _ONWARDS).match(plain, match.end())
        found.append((_bounded(_value(match[5]), *match.groups()[:4], *(onwards.groups() if onwards else ())), unit,
                      _CLAUSE.split(before)[-1], plain[match.end():]))
    return found


def _to_pay(before, after, label):
    """"Hội phí 2 triệu, nộp trễ 14 ngày": 2 triệu is money to pay, not the "vốn" by which a table sets the fee."""
    own = set(re.findall(r'[a-z]+', label))
    return not own & {*re.findall(r'[a-z]+', before), *_PAID.split('|')} and bool(
        re.search(rf'(?<![a-z])(?:{_PAID})(?: (?!{_OTHER_NOUN})[a-z]+){{0,3}}?(?: (?:{_BETWEEN}))*\s*$', before)
        or re.match(r'\s*[a-z]+(?: dong| vnd)? (?:tien |hoi |le )?phi(?![a-z])(?! (?:bao|la|may|the|nhu|ra|moi|mot|hang)\b)', after))


def sum_to_pay(question):
    """(đồng, what is paid) for "hội phí 2 triệu" or "đóng 5 triệu hội phí"; None without exactly one such sum."""
    found = []
    for (low, high, *_), unit, before, after in _asked(question):
        if unit in _KINDS[-1] and low == high and _to_pay(before, after, ''):
            ahead = re.match(r'\s*[a-z]+(?: dong| vnd)? ((?:hoi|le) phi|(?:phi|tien) [a-z]+)', after)
            told = re.sub(rf'(?: (?:{_BETWEEN}|dong|nop|tra))+\s*$', '', ' ' + before.strip())
            found.append((low * _KINDS[-1][unit], ahead[1] if ahead else ' '.join(told.split()[-2:])))
    return found[0] if len(found) == 1 else None


def _stretch(label, value, kind):
    """(the stretch of amounts that a folded cell or sentence covers, in the smallest unit of its kind, where it stands), or None."""
    units = '|'.join(map(_pattern, kind))
    size = lambda word: next(ratio for name, ratio in kind.items() if re.fullmatch(_pattern(name), word))
    own = re.search(rf'\d\s*(?:{units})(?![a-z])', value)
    named = own or re.search(rf'(?<![a-z])(?:{units})(?![a-z])', label)
    if not named:
        return None
    # "Số ngày trễ: 16 - 45": the heading of the column gives the unit.
    after = rf'\s*({units})(?![a-z])(?: dong(?![a-z]))?' if own else r'()(?!\s*(?!tro\b|or\b|and\b)[a-z%])'
    amount = lambda figure, word: round(_value(figure) * size(word or named[0]), 6)
    between = re.search(rf'(?:(?<!\w)(?:tu|from|between)\s+)?(?:(?<!\w)(tren|hon|above|over|more than)\s+)?{_NUMBER}(?:\s*({units})(?![a-z])(?:\s+dong)?)?'
                        rf'\s*(?:to|den|and|-|–)\s*(?:(duoi|below|under)\s+)?{_FIGURE}{after}', value)
    if between:
        above, first, unit, below, last, final = between.groups()
        low, high = amount(first, unit or final), amount(last, final)
        # "Between 90 and 30 days before".
        return ((low, high, not above, not below) if low <= high else (high, low, True, True)), between.span()
    for match in re.finditer(rf'(?:(?<!\w)(tu|from|den)\s*)?{_SIDE}{_NUMBER}{after}({_ONWARDS})?', value):
        first, below, at_most, at_least, above, figure, unit, _, onwards, downwards = match.groups()
        if any(match.groups()[:5]) or onwards or downwards:
            return _bounded(amount(figure, unit), below, at_most or first == 'den', at_least or first in {'tu', 'from'}, above, onwards, downwards), match.span()
    return None


def _compared(question, rows, around=lambda row: ''):
    """For each amount asked: (its stretch, its unit, [(row, the stretch the row covers)]). "800 triệu" and "5 tỷ" are both measured in đồng."""
    cells = [(row, *(cell.partition(': ')[::2] if ' | ' in row[1] and ': ' in cell else ('', cell)))
             for row in rows for cell in fold(row[1]).split(' | ')]
    for asked, unit, before, after in _asked(question):
        kind = _kind(unit)
        stated = [(row, found[0]) for row, label, value in cells if (found := _stretch(label, value, kind))
                  and not ('đồng' in kind and _to_pay(before, after, label or _subject(value) or _measured(around(row))))]
        if stated:
            yield (round(asked[0] * kind[unit], 6), round(asked[1] * kind[unit], 6), *asked[2:]), asked, unit, stated


def _kind(unit):
    return next((kind for kind in _KINDS if unit in kind), {unit: 1})


def _subject(sentence):
    """What a folded sentence measures: "von" in "doanh nghiep von duoi 3 ty dong 4 trieu"."""
    return ' '.join(word for word in re.findall(r'[a-z]+', re.split(r'\d', sentence)[0]) if word not in _STRETCH_WORDS | _ANYONE)


def _measured(above):
    """What the words above a list name as its measure: "von dieu le" in "Hội phí mỗi năm tính theo vốn điều lệ"."""
    parts = re.split(r'\b(?:theo|tuy|phu thuoc(?: vao)?|dua (?:tren|vao)|can cu)\b', fold(above))
    return parts[-1] if len(parts) > 1 else ''


def stretch_spans(question, text):
    """{unit: where the text states a stretch of it ("từ 8 đến 37 ngày")} for the units that the question speaks of."""
    plain = fold(text)
    if len(plain) != len(text) or not re.search(r'\d', plain):
        return {}
    return {unit: found[1] for _, unit, *_ in _asked(question) if (found := _stretch('', plain, _kind(unit)))}


def _run(stated):
    """The longest run of stretches that follow one another without overlapping, the closest ones when several are as long.

    stated: [(line, stretch)]. "Hồ sơ lưu ít nhất 5 năm" stays out of "dưới 4 năm", "từ 4 đến 7 năm", "trên 7 năm".
    """
    runs = [(0, 0, -math.inf, ())]
    for line, (low, high, *_) in sorted(dict(stated).items(), key=lambda item: item[1][:2]):
        count, gap, lines = max((run[0], run[1] - (low - run[2] if run[3] else 0), run[3]) for run in runs if not run[3] or run[2] <= low)
        runs.append((count + 1, gap, high, (*lines, line)))
    return max(runs, key=lambda run: run[:2])[3]


def scale(question, lines, above=''):
    """The lines that split one scale ("dưới 5 ngày", "từ 5 đến 10 ngày", "trên 10 ngày"), () when no two of them do. above: what introduces them."""
    return max((_run([(row[1], stretch) for row, stretch in stated]) for *_, stated in _compared(question, [(0, line) for line in lines], lambda row: above)),
               key=lambda run: (len(run) > 1, len(run)), default=())


def _pattern(unit):
    return _PATTERNS.get(unit) or re.escape(unit)


def _of_asked_table(question, met, around):
    """Late payment and cancellation are both counted in days: the rows of the table whose headings clearly share most words with the question."""
    plain = str.casefold if has_accents(question) else fold

    def said(text):
        """Its words and its pairs of words: "hội phí" is neither "hiệp hội" nor "phí tham dự"."""
        parts = [re.findall(r'[^\W\d_]+', part) for part in re.split(rf'(?<!\w)(?:{plain(_NO_SUBJECT)})(?!\w)|[^\w\s]|\d', plain(unicodedata.normalize('NFC', text)))]
        return {word for part in parts for word in part}, {pair for part in parts for pair in zip(part, part[1:])}
    tables, asked = {}, said(question)
    for row in met:
        tables.setdefault((around(row), columns(row[1])), []).append(row)
    shared = [(len(asked[0] & words_), len(asked[1] & pairs), rows) for (above, names), rows in tables.items()
              for words_, pairs in [said('. '.join((above, *(names or [line for _, line in rows]))))]]
    if len(shared) < 2:
        return []
    best, second = sorted(shared, key=lambda item: item[0] + item[1], reverse=True)[:2]
    ahead = sum(best[:2]) - sum(second[:2])
    return best[2] if ahead > 1 or ahead == 1 and (best[1] > second[1] or not second[0]) else []


def columns(line):
    """The column names of a table row, () for a sentence."""
    return tuple(cell.partition(': ')[0] for cell in line.split(' | ')) if ' | ' in line else ()


def range_rows(question, rows, around=lambda row: '', subject=''):
    """For each amount of the question, the only row whose stretch ("60 to 90 kg", "từ 10 đến dưới 50 tỷ") meets it.

    rows: (passage, line). around: the words that introduce the table of a row. subject: the wording that tells which table is meant.
    Returns {row: the amounts that lead to it, as (figure or None, unit)}, and the rows of other tables that also meet one.
    """
    found, beaten, compared = {}, [], list(_compared(question, rows, around))
    # In "vay dưới 1 tỷ duyệt trong 5 ngày" the amount lent splits the rule, the days only follow from it.
    rule, splitting = lambda row: (around(row), columns(row[1])), {}
    for _, _, unit, stated in compared:
        for key in {rule(row) for row, _ in stated}:
            own = {row[1]: stretch for row, stretch in stated if rule(row) == key}
            if 1 < len(own) == len(_run(own.items())):
                splitting.setdefault(key, set()).add(unit)
    for wanted, asked, unit, stated in compared:
        stated = [(row, stretch) for row, stretch in stated if unit in splitting.get(rule(row), {unit})]
        same = {row for row, stretch in stated if stretch[:2] == wanted[:2]}
        met = [row for row, stretch in stated if (row in same if len(same) == 1 else _meet(wanted, stretch))]
        met = list({row[1]: row for row in reversed(met)}.values())  # Overlapping passages repeat a row.
        chosen = met if len(met) == 1 else _of_asked_table(subject or question, met[::-1], around)
        if len(chosen) == 1:
            found.setdefault(chosen[0], []).append((asked[0] if asked[0] == asked[1] else None, unit))
            beaten += [row for row in met if row != chosen[0]]
    return found, beaten


def holds_amount(question, cell):
    """Is a cell that states nothing but a stretch ("Quy mô: Trên 50 nhân viên") about the amount asked? None when it also names something."""
    value = re.sub(_ANY_UNIT, ' ', fold(cell.partition(': ')[2]))
    if set(re.findall(r'[a-z]+', value)) - _STRETCH_WORDS - set(re.findall(r'[a-z]+', fold(question))):
        return None
    met = [any(_meet(wanted, stretch) for _, stretch in stated) for wanted, _, _, stated in _compared(question, [(0, cell + ' | ')])]
    return any(met) if met else None


def priced_per(unit, text):
    """"500.000 đồng/ngày", "mỗi người": such an amount is multiplied. "Vốn 169 tỷ" only says which row applies."""
    return bool(re.search(rf'(?:/|(?<![a-z])(?:moi|mot|theo|per|each|every|a|an))\s*{_pattern(unit)}(?![a-z])', fold(text)))
