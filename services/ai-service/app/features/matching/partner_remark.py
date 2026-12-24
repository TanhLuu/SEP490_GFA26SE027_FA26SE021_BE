"""The short remark shown with a recommended partner. The server says who buys and who supplies; the model only points
at details of the two posts by quoting them, and every quote is checked, so the remark cannot state what nobody wrote."""
import json
import re
import unicodedata
from dataclasses import dataclass

from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.output_validation import PlainTextOutputValidator, strict_object
from app.features.execution.schemas import Message
from app.features.matching.product_relevance import _two_languages, title_words

MAX_POINTS = 2
# A detail is a phrase; a whole sentence, such as an instruction planted in a post, is not repeated.
MAX_WORDS = 8
QUOTE_CHARS = 60
_QUOTE = {'type': 'string', 'minLength': 1, 'maxLength': QUOTE_CHARS}
REMARK_SCHEMA = {'type': 'object', 'properties': {
    'common': {'type': 'array', 'maxItems': 2, 'items': {'type': 'object',
        'properties': {'mine': _QUOTE, 'theirs': _QUOTE}, 'required': ['mine', 'theirs'], 'additionalProperties': False}},
    'mine_only': {'type': 'array', 'maxItems': 2, 'items': _QUOTE},
    'theirs_only': {'type': 'array', 'maxItems': 2, 'items': _QUOTE}},
    'required': ['common', 'mine_only', 'theirs_only'], 'additionalProperties': False}
# Also right for services and rentals, where "mua" and "bán" are not.
_ROLE = {'BUY': 'đang cần', 'SELL': 'đang cung cấp'}
# Compared by code in the trade table of the same card, so the model never sees them.
_TRADE_LINE = re.compile(r'^(?:Bài đăng liên quan|Giá/ngân sách|Số lượng|Đóng gói|Đơn tối thiểu|Thời gian từ|Thời gian đến):')
# "bột đá" is not a quote of "không có bột đá".
_NEGATED = ''.join(rf'(?<!\b{no} )' for no in ('không', 'không có', 'không cần', 'không nhận', 'chưa', 'chưa có', 'no', 'not', 'without'))
_LABEL = re.compile(r'^(?:Quy cách sản phẩm|Quy cách|Danh mục):\s*')


@dataclass(frozen=True)
class Post:
    direction: str | None
    title: str
    details: str

    @property
    def text(self):
        return '\n'.join(part for part in (self.title, self.details) if part)


def read_post(text):
    """A post as B2B writes it: "BUY: title" for a partner, the title then "BUY" for the viewer. The direction is
    None for other text, such as a company profile."""
    text = re.sub(r'</?[A-Za-z!][^>]*>', ' ', unicodedata.normalize('NFC', text))
    lines = [line.strip() for line in text.splitlines() if line.strip() and not _TRADE_LINE.match(line.strip())]
    direction, title = None, lines[0] if lines else ''
    if match := re.match(r'(BUY|SELL):\s*(.+)', title):
        direction, title = match.groups()
    elif len(lines) > 1 and lines[1] in _ROLE:
        direction = lines.pop(1)
    details = [line for line in (_LABEL.sub('', item) if not item.startswith('Danh mục') else '' for item in lines[1:]) if line]
    return Post(direction, title, '\n'.join(details))


def remark_messages(instruction, mine, theirs):
    def block(post):
        return {'title': post.title, 'details': post.details}
    example = ({'mine': {'title': 'Cần mua sơn nước nội thất', 'details': 'Màu trắng, ít mùi\nSơn 3 tầng văn phòng.'},
                'theirs': {'title': 'Sơn nước nội thất Dulux', 'details': 'Ít mùi, thùng 18 lít\nCó giao hàng.'}},
               {'common': [{'mine': 'sơn nước nội thất', 'theirs': 'Sơn nước nội thất'}, {'mine': 'ít mùi', 'theirs': 'Ít mùi'}],
                'mine_only': ['Màu trắng'], 'theirs_only': ['thùng 18 lít', 'Có giao hàng']})
    return (Message(role='system', content=instruction),
            Message(role='user', content=json.dumps(example[0], ensure_ascii=False)),
            Message(role='assistant', content=json.dumps(example[1], ensure_ascii=False)),
            Message(role='user', content=json.dumps({'mine': block(mine), 'theirs': block(theirs)}, ensure_ascii=False)))


def _plain(text):
    """Text as compared: "50 kg" and "50KG" are one writing."""
    text = unicodedata.normalize('NFC', text).casefold()
    return ' '.join(re.sub(r'(?<!\w)(\d[\d.,]*) +(?=[^\W\d_])', r'\1', text).split())


def _trim(quote):
    return quote.strip(' \n.,;:"“”')


def quoted(quote, post):
    """The quote is written in the post, from word edge to word edge and without the "không" before it."""
    value = _plain(quote)
    return bool(value) and re.search(rf'(?<!\w){_NEGATED}{re.escape(value)}(?!\w)', _plain(post.text)) is not None


def _parts(text):
    """The separate details of a post or of a long quote."""
    parts = (_trim(part) for part in re.split(r'[,;.](?=\s|$)|\n', text))
    return [part for part in parts if len(part) >= 3 and len(part.split()) <= MAX_WORDS]


def _measures(text):
    """(prefix, number, unit) as written: "A4", "37 kW", "1,5 m"."""
    found = []
    for prefix, number, unit in re.findall(r'([^\W\d_]*)(\d[\d.,]*\d|\d)\s*([^\W\d_]*)', _plain(text)):
        number = re.sub(r'\D', '', number) if re.fullmatch(r'\d{1,3}(?:[.,]\d{3})+', number) else number.replace(',', '.')
        found.append((prefix, number, unit))
    return found


def same_detail(mine, theirs, foreign=False):
    """Two quotes state one detail: the shorter one's measures are all in the other, or their words agree."""
    few, many = sorted((_measures(mine), _measures(theirs)), key=len)
    if few:
        return all(any(a[:2] == b[:2] and (a[2] == b[2] or not a[2] or not b[2]) for b in many) for a in few)
    first, second = set(title_words(mine)), set(title_words(theirs))
    if {'khong', 'chua'} & (first ^ second):
        return False
    # An English post beside a Vietnamese one: the model's pairing stands, and the reader sees both quotes.
    if foreign and not many and not first & second and _two_languages(mine, theirs):
        return True
    return bool(first) and (first == second or len(first & second) >= 2)


def one_sided(quotes, post, other, used):
    """Short details of one post that the other does not write; the titles are already shown."""
    found = []
    details, written = Post(None, '', post.details), set(title_words(other.text))
    for quote in (part for item in quotes for part in _parts(item)):
        value, words = _plain(quote), title_words(quote)
        if (any(value in item or item in value for item in used)
                or not quoted(quote, details) or quoted(quote, other) or not _measures(quote) and set(words) <= written):
            continue
        used.add(value)
        found.append(f'“{quote}”')
    return found[:MAX_POINTS]


@dataclass(frozen=True)
class RemarkValidator:
    mine: Post
    theirs: Post
    partner: str
    max_chars: int
    failure_code: ErrorCode = ErrorCode.EXPLANATION_INVALID_RESPONSE
    repair_instruction: str = 'Trả đúng JSON gồm common, mine_only, theirs_only; mọi cụm chép nguyên văn từ đúng bài.'

    def opening(self):
        def says(owner, post):
            return f'{owner} {_ROLE[post.direction]}: “{post.title}”.' if post.direction else ''
        return ' '.join(filter(None, (says('Doanh nghiệp bạn', self.mine), says(self.partner, self.theirs))))

    def validate(self, content):
        try:
            data = json.loads(content, object_pairs_hook=strict_object)
            pairs = [(item['mine'], item['theirs']) for item in data['common']]
            only = data['mine_only'], data['theirs_only']
            if len(data) != 3 or not all(isinstance(value, str) for value in (*sum(pairs, ()), *only[0], *only[1])):
                raise ValueError
        except (ValueError, TypeError, KeyError):
            raise ExecutionError(self.failure_code) from None
        # What both posts word alike needs no model; its pairs add what they word differently. An invented or one-sided
        # pair is dropped, and the remark stays correct without it.
        alike = [(part, part) for part in _parts(self.mine.details)
                 if quoted(part, self.theirs) and (_measures(part) or len(title_words(part)) >= 2)]
        foreign = _two_languages(self.mine.title, self.theirs.title)
        points, used = [], set()
        for mine, theirs in alike + [(_trim(a), _trim(b)) for a, b in pairs]:
            values = {_plain(mine), _plain(theirs)}
            if (len(points) < MAX_POINTS and quoted(mine, self.mine) and quoted(theirs, self.theirs)
                    and same_detail(mine, theirs, foreign) and not any(a in b or b in a for a in values for b in used)):
                points.append(f'“{mine}”' if len(values) == 1 else f'“{mine}” và “{theirs}”')
                used |= values
        # The model often skips the viewer's own requirements; code then takes the first ones the partner does not write.
        ask = one_sided(only[0], self.mine, self.theirs, used) or one_sided([self.mine.details], self.mine, self.theirs, used)
        note = one_sided(only[1], self.theirs, self.mine, used)
        parts = [self.opening(),
                 f'Điểm chung hai bên đều ghi: {"; ".join(points)}.' if points else '',
                 f'Đối tác còn ghi: {"; ".join(note)}.' if note else '',
                 f'Nên trao đổi thêm về: {"; ".join(ask) or "quy cách và cách giao nhận"}.']
        return PlainTextOutputValidator(self.max_chars, self.failure_code).validate('\n\n'.join(filter(None, parts)))
