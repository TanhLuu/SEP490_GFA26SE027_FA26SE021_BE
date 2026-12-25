"""Two lists in one sentence: "Hạng Bạc, Vàng và Kim cương lần lượt đóng 2, 5 và 10 triệu đồng".

A small model pairs the wrong neighbours, so the reader is given one sentence for each pair. A sentence whose lists do
not clearly belong together stays as it is, and a citation always shows the sentence of the document.
"""
import re

from app.core.vietnamese_policy import fold

CAPITALS = ''.join(filter(str.isupper, map(chr, range(ord('A'), ord('ỹ')))))
SENTENCE = re.compile(rf'(?<!TP\.)(?<!TS\.)(?<!ThS\.)(?<!GS\.)(?<!Mr\.)(?<!Ms\.)(?<!Dr\.)(?<=[.!?])\s+(?=[{CAPITALS}•“-])')
_TURN = re.compile(r',?\s*\b(?:lần lượt|theo thứ tự|tương ứng(?! với\b)|respectively)\b\s*|\s+(?=tương ứng với\b)', re.I)
_AND = r',?\s+(?:và|and)\s+'
_BETWEEN = re.compile(rf'(;\s+|{_AND}|,\s+)', re.I)
_NUMBER = r'\d+(?:[.,/:h-]\d+)*'
_AMOUNT = re.compile(rf'(?:(?:từ|trên|dưới|hơn|quá|đến|tới|khoảng|tối đa|tối thiểu|ít nhất|không quá|chưa đến|from|over|under|above|below|up to)\s+)*{_NUMBER}'
                     rf'(?:[^\s\d]*(?:\s+(?!(?:đến|tới|to)\b)[^\W\d]+){{0,3}}\s+(?:đến|tới|to|-|–)\s+(?:dưới\s+)?{_NUMBER})?', re.I)
_UPWARDS = re.compile(r'\s+(?:trở (?:lên|xuống|đi)|or (?:more|less|above|below))\b', re.I)
_LEADING = re.compile(r'(?:(?:theo|từ|kể từ|trong|tại|năm|đối với|với|riêng|cụ thể|ngoài ra|hiện nay|trong đó|in|from|under|for)\b[^,;]*[,;:]\s+)', re.I)
_TITLES = r'(?:ông|bà|anh|chị|cô|thầy|chú|bác|em|bạn|mr|ms|mrs|dr|gs|pgs|ts|ths|ks|bs|ls)\.?'
_CAPITAL = rf'[{CAPITALS}]\w*'
_PERSON = re.compile(rf'\b(?:(?i:{_TITLES})\s+)+{_CAPITAL}(?:\s+{_CAPITAL})*|(?<!\w){_CAPITAL}(?:\s+{_CAPITAL}){{2,}}')
_POST = re.compile(r'(?<!\w)(?:Phó|Trưởng|Chủ (?:tịch|nhiệm)|Tổng [Tt]hư ký|Tổng [Gg]iám đốc|Ủy viên|Uỷ viên|Giám đốc|Chánh|Thư ký|Thủ quỹ|Cố vấn|Kế toán)\b')
_VERB = re.compile(r'\s+(?=(?:được|bị|có|là|đóng|nộp|trả|phải|do|giữ|làm|đạt|chiếm|thuộc|hưởng|nhận|mất|cần|sẽ|đã|không|phụ trách|đảm nhiệm|quản lý|đảm nhận|bắt đầu|kết thúc|diễn ra|gồm|trị giá|tham gia|tương ứng'
                   r'|are|is|was|were|have|has|pay|get|receive|must|will|cost|take|members|days)\b)', re.I)
_JOINING = re.compile(r'\s+(?=(?:đối với|dành cho|cho|với|tại|ở|tới|đến|của|for|to|in)\s)', re.I)
_OPENING = re.compile(r'(?:(?:là|do|gồm|bằng)\s*:?|:)\s+', re.I)
_DENIAL = re.compile(r'(?:\b(?:không|chưa|miễn|not|no)\b\W*(?:\w+\W+)?)$', re.I)
_MAX_CHARS, _MAX_ITEMS = 600, 10


def _framed(parts, stating):
    """("Hội viên hạng", ["Đồng", "Bạc", "Vàng"], "được giảm") for "Hội viên hạng Đồng" | "Bạc" | "Vàng được giảm".

    stating: the list of what is said about the items of the other one. None when it is not clear where it begins.
    """
    first, second, last = parts[0], parts[1], parts[-1]
    # "Không được giảm" | "được giảm 8%": a denial of the first one must not reach the others.
    cut = lambda start, end: None if _DENIAL.search(first[:start]) else (first[:start], [first[start:], *parts[1:-1], last[:end]], last[end:])
    for kind in (_AMOUNT, _PERSON):
        if kind.match(second):
            found, closing = [match for match in kind.finditer(first)], kind.match(last)
            if not found or not closing:
                return None
            if kind is _PERSON:
                return cut(found[-1].start(), closing.end())
            # "2, 5 và 10 triệu đồng một năm": what follows the last figure belongs to all of them; "10%, 20% và 30% giá vé": only "giá vé".
            # "Tối đa 3, 5 và 7 ngày": "tối đa" belongs to all of them as well.
            start = found[-1].start() + (re.search(r'\d', found[-1].group()).start() if second[0].isdigit() else 0)
            figure = re.compile(rf'.*{_NUMBER}[^\s,;]*')  # With what is glued to it: "10%", "18h".
            unit, end = first[start:][figure.match(first[start:]).end():], figure.match(re.match(rf'.{{{closing.end()}}}[^\s,;]*', last).group()).end()
            if unit and not last[end:].startswith(unit):
                return cut(start, len(last))
            upwards = _UPWARDS.match(last, end + len(unit))
            return cut(start, upwards.end() if upwards else end + len(unit))
    if stating and (opening := _OPENING.match(first)):
        return cut(opening.end(), len(last))
    word, verb = second.split()[0], _VERB.search(last)
    end = verb.start() if verb else len(last)
    end = len(last) if stating else end
    names = [match.span() for match in re.finditer(rf'(?<!\w){_CAPITAL}\.?(?:\s+{_CAPITAL}\.?)*', first)] if word[0].isupper() else []
    if names and (post := _POST.search(first)):
        return cut(post.start(), end)
    again = [match.start() for match in re.finditer(rf'(?<!\w){re.escape(word)}(?!\w)', first, 0 if word[0].isupper() else re.I)]
    if again:  # "Phó Chủ tịch" | "Chủ tịch": the first of them begins with "Phó".
        return cut(next((start for start, stop in names if start <= again[-1] < stop), again[-1]), end)
    if names and len(first[names[-1][0]:].split()) <= 5:
        return cut(names[-1][0], end)
    return None if stating else cut(0, end)


def _lists(sentence):
    """The two lists in the order in which the sentence has them, each as _framed gives it, and the text before them."""
    turns = list(_TURN.finditer(sentence))
    if len(turns) != 1 or len(sentence) > _MAX_CHARS:
        return None
    before, after = sentence[:turns[0].start()], sentence[turns[0].end():]
    left, right = (_BETWEEN.split(text) for text in (before, after))
    if len(left) == 1 and len(right) % 4 == 1 and len(right) > 1:
        # "Mức giảm lần lượt là 10%, 20% và 30% đối với hạng Đồng, Bạc, Vàng": 2n - 1 parts.
        parts, middle = right[::2], len(right) // 4
        joining = _JOINING.search(parts[middle])
        return joining and _AMOUNT.match(parts[1]) and (before, [*parts[:middle], parts[middle][:joining.start()]], [parts[middle][joining.end():], *parts[middle + 1:]])
    if len(right) == 1 and not re.search(r'\w', after) and len(left) % 4 == 1 and len(left) > 1:
        # "Silver and Gold members pay 2 and 5 million, respectively".
        parts, middle = left[::2], len(left) // 4
        amount = _AMOUNT.search(parts[middle])
        return amount and amount.start() and ('', [*parts[:middle], parts[middle][:amount.start()].rstrip()], [parts[middle][amount.start():], *parts[middle + 1:]])
    if len(left) == 1 or len(right) == 1:
        return None
    said = right[::2]
    amounts = next((index for index, part in enumerate(said) if index and not _AMOUNT.match(part)), len(said)) if _AMOUNT.match(said[1]) else len(said)
    joined = next((index // 2 + 2 for index in range(1, len(right), 2) if re.fullmatch(_AND, right[index], re.I)), amounts)
    parts = left[::2]
    if len(parts) != joined and (lead := _LEADING.match(before)):
        parts = [lead.group(), *_BETWEEN.split(before[lead.end():])[::2]]
        parts = [parts[0] + parts[1], *parts[2:]] if len(parts) == joined + 1 else left[::2]
    if len(parts) > joined:
        # "Ban Truyền thông, Ban Kế hoạch và Đầu tư" are two.
        beginning = {part.split()[0] for part in parts[1:]}
        whole = [re.split(rf'(?:;\s+|{_AND}|,\s+)(?={re.escape(word)}\s)', before, flags=re.I) for word in beginning
                 if re.search(rf'(?<!\w){re.escape(word)}\s', parts[0], re.I)]
        whole = [own for own in whole if len(own) == joined]
        parts = whole[0] if len(whole) == 1 else parts
    if len(parts) != joined:
        return None
    return '', parts, [*right[:2 * joined - 2:2], ''.join(right[2 * joined - 2:])]


def one_by_one(sentence):
    """["Hạng Bạc đóng 2 triệu đồng.", "Hạng Vàng đóng 5 triệu đồng.", …], or [] when the sentence does not give two such lists."""
    lists = _lists(sentence.strip().rstrip('.;'))
    if not lists or not 2 <= len(lists[1]) == len(lists[2]) <= _MAX_ITEMS:
        return []
    opening, *framed = lists[0], *(_framed(part, index == 1) for index, part in enumerate(lists[1:]))
    if not all(framed):
        return []
    (lead, items, trail), (joint, values, tail) = framed
    lead = re.sub(r'\b(?:các|những)\s+', '', lead, flags=re.I)  # "Điểm chuẩn các ngành" of one of them.
    if len({fold(item.casefold()) for item in items}) < len(items) or any(not re.search(r'\w', text) for text in (*items, *values)):
        return []
    written = [' '.join(' '.join((opening, lead, item, trail, joint, value, tail)).split()) for item, value in zip(items, values)]
    return [re.sub(r'\s+([,;:.%])', r'\1', text[:1].upper() + text[1:]).rstrip(' ,;') + '.' for text in written]


def read_in_turn(line):
    """The line with each pair on a line of its own."""
    if ' | ' in line or not _TURN.search(line):
        return [line]
    pieces, kept = [], 0  # What is not rewritten stays exactly as the line has it.
    for start, end in zip([0, *(gap.end() for gap in SENTENCE.finditer(line))], [*(gap.start() for gap in SENTENCE.finditer(line)), len(line)]):
        if pairs := one_by_one(line[start:end]):
            pieces += [line[kept:start].strip(), *pairs]
            kept = end
    return [piece for piece in (*pieces, line[kept:].strip() if kept else line) if piece]


def as_written(text, content):
    """The text as the document has it, '' when it is not there."""
    if text in content:
        return text
    return next((sentence.strip() for line in content.splitlines() if ' | ' not in line and _TURN.search(line) for sentence in SENTENCE.split(line)
                 if text.strip(' .') in {own.strip(' .') for own in one_by_one(sentence)}), '')
