"""A question in Vietnamese about a part of a document in another language: "kế hoạch kiểm thử" is its "3. Test Plan".

The other readers find a part by the words of its heading, which a translated topic does not share; what is left is a small
model that picks a passage, counts what it happens to see and mixes two sections up. Here the server reads the topic out of
the question, finds the heading, list, column or definition with the same meaning, and shows, lists or counts it itself. A
topic that means nothing in the document for certain is left to the reader.
"""
from dataclasses import dataclass, replace
from decimal import Decimal
from itertools import product
import json
import re
import unicodedata

from app.core.errors import ErrorCode, ExecutionError
from app.core.vietnamese_policy import fold
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.document_lists import _lists, _quotes
from app.features.assistant.document_sections import section_text
from app.features.assistant.grounded_reader import _compared, other_documents
from app.features.assistant.numbered_sections import (
    _outline, _path, _Section, _written, caption, document_reference, inner_sections, scoped_hits)
from app.features.assistant.question_reasoning import FieldsValidator, TOPIC_EXAMPLES, TOPIC_PROMPT
from app.features.execution.embeddings import cosine
from app.features.execution.output_validation import evidence_numbers
from app.features.execution.schemas import ExecutionRequest, Message

_SURE, _AHEAD = .68, .05  # Meaning alone: how alike, and how far ahead of the next one.
_NEAR, _WELL_AHEAD = .65, .14  # "Chi tiết về tài xế giao hàng": less alike, with nothing else near it.
_BOTH_SURE = .67  # The topic and its translation together: what the document has is above, what it does not have below.
_ENGLISH_SCHEMA = {'type': 'object', 'properties': {'text': {'type': 'string', 'pattern': "^[A-Za-z][A-Za-z0-9' -]{1,59}$"}}, 'required': ['text'], 'additionalProperties': False}
_LIKELY = .57  # Enough when there is only one thing it can be.
_MAX_NAMES = 90

# ---- what a question asks for ----
def _plain(text):
    """Without accents, for a question typed without them; a pattern stays a pattern."""
    return ''.join(char for char in unicodedata.normalize('NFD', text.replace('đ', 'd').replace('Đ', 'D')) if not unicodedata.combining(char))


def _around(words):
    """What may stand on either side of a topic, for a question typed with accents and for one without."""
    def listed(accented, left_out=()):
        found = (word if accented else _plain(word) for word in words.split('|') if word not in left_out)
        return '|'.join(sorted(found, key=lambda word: len(re.sub(r'\(.*?\)', '', word)), reverse=True))
    # Typed without accents, "loai ve" ends with a "vé" and not with "về".
    return {accented: (re.compile(rf'(?:(?:{listed(accented)}) )+'), re.compile(rf"(?: (?:{listed(accented, () if accented else ('về',))}))+$")) for accented in (True, False)}


_SOFT = ('hãy|xin|vui lòng|làm ơn|giúp|nhờ|bạn|em|anh|chị|trợ lý|cho|tôi|mình|tớ|biết|xem|hỏi|muốn|cần|có thể|thế|vậy|còn|thì|rồi|với|à|ạ|nhé|nha|nhỉ|đi|nữa|hen|giùm|dùm|hộ|lại|trong|theo|ở|ở đây|đấy|này|đó|'
         'kia|trên|nói|nêu|kể|đọc|viết|ghi|về|của|các|những|một số|một vài|ra|rõ|hơn|thêm|cụ thể|đầy đủ|ngắn gọn|gồm|bao gồm|có|như|nào|như thế nào|thế nào|ra sao|là|gì|cái|cái gì|điều|điều gì|được|liệt kê|từng|tất cả|toàn bộ|và|'
         'sao|thông tin gì|thông tin nào|nội dung gì|nội dung nào|hiểu|tìm hiểu|tóm tắt|tổng hợp|khái quát|giải thích|trình bày|thể hiện|đề cập|đưa ra|mục|phần|chương|ok|được sử dụng|đã sử dụng|được dùng|đã dùng|đang dùng')
_WORDY = _SOFT + '|thông tin|nội dung|chi tiết|tên|danh sách|tài liệu|báo cáo|văn bản|file|giới thiệu|mô tả|số|đồ án|dự án|đề tài'  # May also belong to the name: "thông tin dự án".
_AROUND, _AROUND_WORDY = _around(_SOFT), _around(_WORDY)
# Words of two syllables, one of which is asking elsewhere: "điều kiện" is no "kiện", a "phần mềm" no "mềm" and a "vắc xin" asks for nothing.
_WHOLE_WORDS = (
    'vắc xin|vac xin|trẻ em|em bé|anh em|chị em|đàn em|tiếng anh|nước anh|bạn hàng|bạn bè|bạn học|người bạn|bạn đọc(?! cho| giúp| hộ| lại| xem| kỹ| tài)|trợ lý (?:giám đốc|pháp lý|kinh doanh|hành chính)|'
    'hiện có|sẵn có|hạng mục|danh mục|khoản mục|chuyên mục|tiểu mục|đầu mục|mục tiêu|mục đích|thành phần|cổ phần|học phần|khẩu phần|hợp phần|phần mềm|phần cứng|phần thưởng|phần ăn|phần quà|phần trăm|phần việc|phần thi|'
    'huy chương|niệm chương|hiến chương|văn chương|chương trình|điều khoản|điều kiện|điều lệ|điều dưỡng|điều phối|điều động|điều hòa|điều hoà|điều tra|điều trị|điều hành|điều chỉnh|điều chế|điều tiết|điều ước|điều luật|điều khiển|điều độ|'
    r'thế chấp|thế mạnh|thế hệ|thế giới|thế kỷ|thế vận hội|lợi thế|tư thế|vị thế|ưu thế|xu thế|thay thế|sao lưu|sao kê|sao chép|sao chụp|sao y|bản sao|ngôi sao|công chứng sao|\d+ sao|'
    'cần cẩu|cần trục|cho thuê|cho vay|cho mượn|cho phép|cho tặng|đầu ra|lối ra|cửa ra|ra vào|ra mắt|ra quân|lối đi|đường đi|chuyến đi|lượt đi|chiều đi|công văn đi|văn bản đi|đi lại|chuyến về|lượt về|chiều về|vòng về|vé về|về hưu(?! trí)|'
    'còn lại|trả lại|học lại|thi lại|đổi lại|làm thêm|tăng thêm|cộng thêm|học thêm|thêm giờ|rõ ràng|cấp trên|tầng trên|bên trong|theo dõi|hộ gia đình|hộ kinh doanh|hộ chiếu|hộ lý|hộ khẩu|hộ tịch|hộ nghèo|hộ dân|bảo hộ|căn hộ|nông hộ|chủ hộ|giám hộ|'
    'nhà ở$|chỗ ở$|nơi ở$|đất ở$|ở trọ|bài viết|chữ viết|thi viết|viết tắt|giọng nói|bài nói|tiếng nói|lời nói|kỹ năng (?:nói|đọc|viết)|phòng đọc|bài đọc|người đọc|đọc hiểu|kể chuyện|'
    'ghi chép|ghi chú|ghi nợ|ghi hình|ghi âm|ghi danh|bút ghi|bản ghi|lượt xem|người xem|vé xem|câu hỏi|bảng hỏi|phiếu hỏi|hỏi đáp(?! án| số)|giúp việc|giúp đỡ|mong muốn|hiểu biết|bàn là(?! gì| ai| bao)|giặt là(?! gì| ai| bao)|bài trình bày|cách trình bày|'
    # Those in front of or behind a word that is a condition elsewhere.
    'người dùng|đồ dùng|dùng thử|tiêu dùng|tín dụng|xây dựng|nội dung|dung lượng|dung dịch|dung tích|dụng cụ|áp dụng|công dụng|tác dụng|(?:quyền|mục đích|hình thức|hướng dẫn|phí|điều khoản|thời gian|thời hạn|quy định) sử dụng|không gian|không khí|hàng không|trên không|'
    'trả trước|trả sau|sau đại học|sau bán hàng|sau sinh|trước sinh|cửa trước|cửa sau|bằng cấp|bằng khen|bằng lái|bằng sáng chế|bằng chứng|văn bằng|bên phải|phải thu|phải trả|hợp nhất|để xe|nước ngoài|ngoài trời|ngoài giờ|bên ngoài|'
    'sĩ số|mã số|chỉ số|hệ số|tỷ số|tỉ số|dân số|doanh số|con số|thông số|tần số|biển số|điểm số|tỷ lệ|số lượng|số liệu|số hiệu|số dư|số tiền|số điện thoại|số tài khoản|chữ số|nha khoa|nha sĩ|hen suyễn|bệnh hen|khấu trừ|giảm trừ|loại trừ|cây giống|con giống|hạt giống|giống cây|giống lúa')
_WHOLE_WORD = {accented: re.compile(rf'(?<!\w)(?:{words})(?!\w)') for accented, words in ((True, _WHOLE_WORDS), (False, _plain(_WHOLE_WORDS)))}
_NUMBERS = dict(một=1, hai=2, ba=3, bốn=4, năm=5, sáu=6, bảy=7, tám=8, chín=9, mười=10)
_NUMBER = rf"(?:\d{{1,3}}(?:[.,]?\d{{3}})*|{'|'.join(_NUMBERS)})"
# How a test, a delivery or an application ended: the words of a question, and the column of a table that counts it.
_STATES = {'failed': 'không đạt|chưa đạt|không qua|không pass|không thành công|fail|failed|trượt|rớt|thất bại|lỗi|hỏng', 'passed': 'đạt|pass|passed|qua|thành công|đạt yêu cầu',
           'pending': 'chưa chạy|chưa thực hiện|chưa kiểm thử|chưa làm|chưa xong|đang chờ|chờ|pending'}
_STATE_WORDS = '|'.join(sorted('|'.join(_STATES.values()).split('|'), key=len, reverse=True))
# What a figure measures, and how else a document writes it: "500 ms", "30 giây" for "30 seconds".
_MEASURES = {'ms|mili giây|mi li giây': 'ms|milliseconds?|mili giay|mi li giay', 'giây|s': 's|sec|seconds?|giay', 'phút': 'min|mins|minutes?|phut', 'giờ|tiếng|h': 'h|hours?|hrs?|gio|tieng|:[0-5][0-9]',
             'ngày(?: công| phép| làm việc)?': 'days?|working days?|ngay', 'đêm': 'nights?|dem', 'buổi': 'sessions?|buoi', 'tuần(?: lễ)?': 'weeks?|tuan', 'tháng': 'months?|thang', 'quý': 'quarters?|quy', 'năm': 'years?|nam',
             'phần trăm': '%|percent|per cent|phan tram', '(?:nghìn|ngàn|k)(?: (?:đồng|vnđ|vnd|đ))?': '(?:nghin|ngan|k|thousand)(?: (?:dong|vnd|d))?', '(?:triệu|tr)(?: (?:đồng|vnđ|vnd|đ))?': '(?:trieu|tr|million|m)(?: (?:dong|vnd|d))?', '(?:tỷ|tỉ)(?: (?:đồng|vnđ|vnd|đ))?': '(?:ty|ti|billion|bn)(?: (?:dong|vnd|d))?', 'đồng|vnđ|vnd|đ': 'dong|vnd|d',
             'usd|đô|đô la|đô la mỹ|đô mỹ': 'usd|dollars?|do la|do', 'eur|euro|ơ rô': 'eur|euros?', 'gbp|bảng|bảng anh': 'gbp|pounds?', 'kg|ký|kí|ki lô|cân': 'kg|kgs|kilograms?|kilos?|ky|ki|can', 'g|gam|gram': 'g|gr|grams?|gam', 'mg': 'mg', 'tấn': 'tons?|tonnes?|tan', 'tạ': 'ta', 'yến': 'yen',
             'lít|l': 'l|lit|lít|lit(?:er|re)s?', 'ml': 'ml', 'mét|m': 'm|met|met(?:er|re)s?', 'mét vuông|m2|m²': 'm2|met vuong|sqm|sq m|square met(?:er|re)s?', 'mét khối|m3|m³|khối': 'm3|met khoi|khoi|cubic met(?:er|re)s?', 'cm|phân': 'cm|centimet(?:er|re)s?', 'mm|ly': 'mm|millimet(?:er|re)s?',
             'km|cây số|ki lô mét': 'km|kilomet(?:er|re)s?|cay so', 'héc ta|hecta|ha': 'ha|hecta|hectares?', 'kb': 'kb', 'mb': 'mb|megabytes?', 'gb': 'gb|gigabytes?', 'tb': 'tb', 'mbps': 'mbps', 'hz|khz|mhz|ghz': 'hz|khz|mhz|ghz', 'db|đề xi ben': 'db|decibels?', 'w|kw|kwh|v|kv|bar|psi|pa|kcal|calo|ppm|dpi|px|fps|rpm|inch': '', 'tokens?': 'tokens?', 'vus?': 'vus?|virtual users?',
             'độ(?: c| f)?': 'do(?: c| f)?|degrees?(?: c| f| celsius)?|c|f', 'người|thành viên|hội viên': 'nguoi|people|persons?|members?|thanh vien|hoi vien|participants?|users?', 'lần': 'lan|times?', 'trang': 'trang|pages?', 'điểm': 'diem|points?'}
_MEASURE_NAMES = '|'.join(sorted((name for names in _MEASURES for name in re.split(r'\|(?![^(]*\))', names)), key=len, reverse=True))
_PATTERNS = {name: {True: re.compile(pattern), False: re.compile(_plain(pattern))} for name, pattern in dict(
    FIGURE=rf'(?:(?:con )?số |giá trị |mốc |mức )?(?P<topic>\d[\d.,]*\d|\d)(?: (?P<unit>{_MEASURE_NAMES}))?(?P<noun>(?: [^\W\d_]+){{1,3}}?)??(?: (?:này|đó|ở đây|trong tài liệu|trong báo cáo))?(?: (?:là|có|nghĩa là|nghĩa|thể hiện|nói lên|nói về|nói|chỉ|biểu thị|ở đâu|từ đâu))+(?: (?:số|con số|cái|điều|về|ra|gì|đâu|sao|vậy|thế))*',
    BLAMED=rf'(?P<before>.*?)(?<!\w)(?P<count>{_NUMBER}) (?P<topic>.+?) (?:mà |thì )?(?:sao|tại sao|vì sao) .*\b(?:nói|bảo|báo|trả lời|ghi|nêu|đếm|đưa ra|liệt kê)\b.*',
    CLAIMED=rf'(?P<before>.*?)(?<!\w)(?P<count>{_NUMBER}) (?P<topic>.+?) (?:(?:là )?(?:đúng|phải|chính xác)(?: (?:không|chưa|rồi|vậy|ạ|à|hả))*|hả|à|ạ|chứ|không)',
    COUNTED=r'(?P<before>.*?)\b(?:bao nhiêu|mấy|số lượng|tổng số)\b(?P<topic>.*?)(?: (?:là|có|gồm) (?:bao nhiêu|mấy))?',
    STATE=rf'(?:.*?\b)??(?:(?:bao nhiêu|mấy|số lượng|tổng số|số) (?P<topic>.+?)|(?:có )?(?P<other>.+?) nào)(?: (?:mà|đã|đang|vẫn|còn|có|là|được|bị|kết quả|trạng thái|ở))* (?P<state>{_STATE_WORDS})(?P<place> .*?)??(?: (?:là bao nhiêu|không|chưa|hay|vậy|thế|ạ|à|nhỉ))*',
    MEANT=r'(?P<topic>.+?) (?:(?:có )?nghĩa là gì|là (?:cái )?gì|được hiểu là gì|được hiểu (?:như )?thế nào)|(?:khái niệm|định nghĩa)(?: của| về)? (?P<other>.+?)(?: là gì)?',
    LISTED=rf'(?P<before>(?:.*?\b)??)(?:(?:liệt kê|kể tên|kể ra|kể|nêu tên|danh sách|tất cả|toàn bộ|từng|các|những) (?:các |những )?|(?:nêu|nêu ra|gồm|bao gồm|có|đưa ra|trình bày) (?={_NUMBER} ))(?:(?P<count>{_NUMBER}) )?(?P<topic>.+)',
    SHOWN=r'\b(?:nội dung|chi tiết|thông tin|tóm tắt|tổng hợp|khái quát|giải thích|trình bày|mô tả|giới thiệu|nói|nêu|viết|ghi|xem|đọc|gồm|có gì|có những gì|phần|mục|thế nào|như nào|ra sao|biết|hiểu)\b').items()}
# Words that make a question about more than the topic: who, when, why, a comparison, a verb of its own.
_MORE = ('ai|nào|gì|bao nhiêu|khi nào|khi|đâu|vì sao|tại sao|sao|nếu|không|chưa|là|(?<!thiết )bị|phải|vì|hay|hoặc|để|bằng|khác|giống|hơn|so sánh|so với|trước|sau|ngoài(?! phạm vi)|(?<!loại )trừ|mỗi|từng|sử dụng|dùng|nhất|nên|phụ trách')
_CONDITION = {True: re.compile(rf'(?<!\w)(?:{_MORE})(?!\w)'),
              False: re.compile(r'\b(?:nao|gi|bao nhieu|khi nao|vi sao|tai sao|neu|khong|la|(?<!thiet )bi|hoac|khac|giong|hon|so sanh|so voi|truoc|ngoai(?! pham vi)|tung|su dung|dung|nhat|phu trach)\b')}
# "Mục đích của các loại kiểm thử": the part about the thing says what it is for.
_ABOUT = {True: re.compile(r'(?:tác dụng|công dụng|mục đích|ý nghĩa|vai trò|lợi ích|đặc điểm|nhiệm vụ) (?:của |trong )?(?:các |những |từng |mỗi )?(.+)')}
_ABOUT[False] = re.compile(_plain(_ABOUT[True].pattern))
_FILLER = {accented: re.compile(rf'(?<=\w) (?:{words}) (?=\w)') for accented, words in ((True, 'chi tiết|cụ thể|đầy đủ|chi tiết các|chi tiết của'), (False, 'chi tiet|cu the|day du|chi tiet cac|chi tiet cua'))}
_PROPER = re.compile(r'(?<=\w )(?:[A-ZĐÀ-Ỹ][^\W\d_]+)(?: [A-ZĐÀ-Ỹ][^\W\d_]+)+')  # Two or more words with a capital letter, within the sentence.
_ENDS = {True: re.compile(r'^(?:(?:hãy|cho|tôi|mình|em|biết|xem|hỏi|thế|vậy|còn|trong|tài liệu|báo cáo|này|bạn|ơi) )+|(?: (?:vậy|thế|ạ|à|nhỉ|nhé|đó|này))+$')}
_ENDS[False] = re.compile(_plain(_ENDS[True].pattern))
# "Tên nhóm là gì", "thanh toán qua cổng nào": one value of the document, not a part of it.
_VALUE = {True: re.compile(r'^(?:tên|mã|mã số|số|ngày|giờ|năm|địa chỉ|email|giá|phí|lệ phí) .*(?:là gì|nào|bao giờ)$|^(?!.*(?<!\w)(?:các|những|gồm) ).*(?<!thế )(?<!như )nào$')}
_VALUE[False] = re.compile(_plain(_VALUE[True].pattern))
_AMOUNT = {True: re.compile(r'(?:tổng )?số (?!tiền)'), False: re.compile(r'(?:tong )?so (?!tien)')}
_EXPLAIN = re.compile(r'\b(?:chi tiết|chi tiet|giải thích|giai thich|mô tả|mo ta|nói rõ|noi ro|cụ thể|cu the)\b')
_INSIDE = {True: re.compile(r' (?:trong|của|ở|thuộc|nằm trong) '), False: re.compile(r' (?:trong|cua|o|thuoc|nam trong) ')}


@dataclass(frozen=True)
class Asked:
    kind: str       # COUNT, STATE, LIST, MEANING, SHOW or FIGURE.
    topics: tuple   # The readings of the topic, the most likely one first.
    place: tuple = ()  # The part of the document a count is about.
    claimed: int | None = None
    state: str = ''  # "failed" for "bao nhiêu ca bị lỗi".


class Wording:
    """The words of a question without the name of its document, typed with accents or without."""

    def __init__(self, question, hits):
        words = re.findall(r'\d+(?:[.,/]\d+)*|[^\W_]+', unicodedata.normalize('NFC', question).casefold())
        self.hits, rest = scoped_hits(question, hits, document_reference(section_text(question)))
        left, kept = rest.split(), []
        for word in words:
            if left and left[0] == fold(word):
                kept.append(word)
                left = left[1:]
        self.accented = any(not word.isascii() for word in words)
        self.text = ' '.join(words if left else kept)

    def joined(self, part):
        """Words of two syllables written as one, so that neither of them is taken for a word of its own."""
        return _WHOLE_WORD[self.accented].sub(lambda match: match[0].replace(' ', '_'), part)

    def bare(self):
        """The question without the words that only address the assistant."""
        return _ENDS[self.accented].sub('', self.joined(self.text)).replace('_', ' ')

    def trimmed(self, part, around=_AROUND_WORDY):
        before, after = around[self.accented]
        part = self.joined(part.strip())
        part = part[before.match(part + ' ').end():] if before.match(part + ' ') else part
        return after.sub('', ' ' + part).strip().replace('_', ' ')

    def topics(self, part):
        """The readings of a topic, the most likely one first; none when it says more than a topic."""
        short = self.trimmed(part)
        if not short:
            return ()
        found = [_FILLER[self.accented].sub(' ', one) for one in (self.trimmed(part, _AROUND), short)
                 if len(one.split()) <= 8 and not _CONDITION[self.accented].search(self.joined(one))]
        return tuple(dict.fromkeys(found))


def asked_for(question, hits, states=True):
    """(what is asked for, the hits of the documents it names); None when the question asks for something else."""
    wording, everything = Wording(question, hits), hits
    hits, accented, text, trimmed, topics = wording.hits, wording.accented, wording.text, wording.trimmed, wording.topics

    def matched(name, part=text):
        return _PATTERNS[name][accented].fullmatch(part)

    def number(match):
        count = match['count']
        return count and (int(re.sub(r'[.,]', '', count)) if count[0].isdigit() else {name if accented else _plain(name): value for name, value in _NUMBERS.items()}[count])
    bare = wording.bare()
    share = Wording(re.sub(r'(?<=\d)\s*%', ' phần trăm' if accented else ' phan tram', question), everything).bare() if '%' in question else bare
    if (figure := matched('FIGURE', share)) and (figure['unit'] or not figure['topic'].isdigit() or int(figure['topic']) > 20):
        # "3 giá trị cốt lõi là gì" wants the three; "1.448 test cases là gì" the figure.
        return Asked('FIGURE', (figure['topic'],), tuple(' '.join(filter(None, (figure[part] or '' for part in ('unit', 'noun')))).split())), hits
    for name in ('BLAMED', 'CLAIMED'):
        if (match := matched(name)) and not trimmed(match['before']) and (found := topics(match['topic'])):
            return Asked('COUNT', found, (), number(match)), hits
    if states and (match := matched('STATE')) and (found := topics(match['topic'] or match['other'])):
        state = next(name for name, said in _STATES.items() if match['state'] in (said if accented else _plain(said)).split('|'))
        place = topics(match['place'] or '')
        if place or not trimmed(match['place'] or ''):
            return Asked('STATE', found, place, state=state), hits
    if match := matched('COUNTED'):
        if re.match(r' ti[eề]n\b', match['topic']):
            return None  # "Tổng số tiền là bao nhiêu" asks for an amount.
        place = topics(match['before'])
        if trimmed(match['before']) and not place:
            return None
        if not trimmed(match['topic']):  # "Số ca kiểm thử là bao nhiêu"; "phí gửi xe là bao nhiêu" asks for no count.
            return (Asked('COUNT', place), hits) if place and _AMOUNT[accented].match(bare) else None
        found = topics(match['topic'])
        if found and not place and (inside := _INSIDE[accented].search(match['topic'])):
            within = topics(match['topic'][inside.end():])
            return Asked('COUNT', (*topics(match['topic'][:inside.start()]), *found) if within else found, within), hits
        return (Asked('COUNT', found, place), hits) if found else None
    if _VALUE[accented].search(bare):
        return None
    if match := matched('MEANT', bare):
        if found := topics(match['topic'] or match['other']):
            several = re.match(r'(?:các|những|cac|nhung) ', match['topic'] or '')
            return Asked('LIST' if several else 'MEANING', found), hits
    if (match := matched('LISTED')) and not trimmed(match['before']) and (found := topics(match['topic'])):
        return Asked('LIST', found, (), number(match)), hits
    about = _ABOUT[accented].fullmatch(trimmed(text))
    if (about or _PATTERNS['SHOWN'][accented].search(text) or len(text.split()) <= 8) and (found := topics(text)):
        return Asked('SHOW', (*found, *topics(about[1])) if about else found), hits
    return None


# ---- the same meaning ----
_SMALL = frozenset('of and the for in on to a an & with'.split())
_ALSO = re.compile(r'\b(?:(bai kiem thu|bai kiem tra|truong hop kiem thu|truong hop kiem tra|bai test|ca test|test ?cases?)|(hieu suat)|(kiem tra|test)|(muc dich)|(lich trinh|thoi gian bieu)|(bao cao))\b')
_ONE = ('ca kiem thu', 'hieu nang', 'kiem thu', 'muc tieu', 'lich', 'ket qua')  # Two Vietnamese names of one thing.


def _bag(text):
    text = _ALSO.sub(lambda match: _ONE[match.lastindex - 1], fold(text))
    return frozenset(text.split()) - {'cac', 'nhung', 've', 'cua', 'va', 'cho', 'co'}


def _english(name):
    """One spelling for "Test Cases", "testcase" and "test case (approved)"."""
    text = re.sub(r'\([^)]*\)', ' ', name.casefold())
    words = [re.sub(r'(?<=\w{2}[^s\W])s$', '', word) for word in re.findall(r'[^\W_]+', text) if word not in _SMALL]
    return ''.join('test' if word == 'testing' else word for word in words)


def _meanings():
    """({English name: its Vietnamese meanings}, {English word: its Vietnamese meanings}): a "plan" is a kế hoạch or a gói."""
    from app.features.assistant.document_summary import _HEADING_TERMS, _HEADINGS, _PHRASES, _TERMS, _WORDS
    whole, terms = {}, {}
    for name, meaning in (*_HEADINGS.items(), *_PHRASES.items()):
        whole.setdefault(_english(name), set()).add(_bag(meaning))
    for word, meaning in (*_HEADING_TERMS.items(), *_WORDS.items(), *_TERMS.items()):
        terms.setdefault(word.removesuffix('s'), set()).add(meaning)
    return whole, terms


def _glossed(name, whole, terms):
    """The Vietnamese words of an English name, as far as the dictionaries know them."""
    if known := whole.get(_english(name)):
        return next(iter(known))
    words = [word for word in re.findall(r'[a-z]+', name.casefold()) if word not in _SMALL]
    return _bag(' '.join(min(terms.get(word.removesuffix('s'), ('',))) for word in words))


def _spoken(topic, whole, terms):
    """The words of a topic with the English ones in Vietnamese: "test case hệ thống", "system test case"."""
    said = []
    for word in _ALSO.sub(lambda match: _ONE[match.lastindex - 1], fold(topic)).split():
        meanings = whole.get(_english(word)) or terms.get(word.removesuffix('s')) if len(word) > 3 else None
        said.append(' '.join(min(map(sorted, meanings))) if meanings and _english(word) in whole else min(meanings) if meanings else word)
    return _bag(' '.join(said))


def _bags(name, whole, terms):
    """Everything an English name can mean by the dictionaries; nothing when one of its words is unknown."""
    if known := whole.get(_english(name)):
        return known
    words = [word for word in re.findall(r'[a-z]+', re.sub(r'\([^)]*\)', ' ', name.casefold())) if word not in _SMALL]
    known = [terms.get(word.removesuffix('s')) for word in words]
    return {_bag(' '.join(meanings)) for meanings in product(*known)} if 0 < len(words) <= 5 and all(known) else set()


def _same(topic, name, whole, terms, title=frozenset()):
    """The dictionaries of the assistant say that both are one thing; no model is asked.

    title: what the title of the document says already, as "của câu lạc bộ" about the "House rules" of a club.
    """
    said = _bag(topic) - title
    if not title and _english(topic) == _english(name) or said and said in whole.get(_english(name), ()):
        return True
    return said != frozenset() and said in _bags(name, whole, terms)


def known_elsewhere(topic, meanings, whole, terms):
    """The dictionaries know the topic by another name than one with these meanings: "công cụ" are "Tools" and no "Technique"."""
    said = _bag(topic)
    return bool(meanings) and said not in meanings and (any(said in known for known in whole.values()) or any(said == _bag(meaning) for known in terms.values() for meaning in known))


async def in_english(grounded, command, phrase):
    """What the phrase of a question is called in English, '' when the model has no usable word for it."""
    request = ExecutionRequest(tenant_id=command.tenant_id, correlation_id=command.correlation_id, capability=TOPIC_PROMPT.key, requested_max_output_tokens=40,
        messages=(Message(role='system', content=TOPIC_PROMPT.instruction),
                  *(Message(role=role, content=text) for said, told in TOPIC_EXAMPLES for role, text in (('user', said), ('assistant', json.dumps(dict(text=told))))),
                  Message(role='user', content=phrase)))
    try:
        told = await grounded.execution.execute(request, prompt=TOPIC_PROMPT, response_schema=_ENGLISH_SCHEMA, validator=FieldsValidator(('text',)), repair_invalid_output=False)
    except ExecutionError as error:
        if error.code not in {ErrorCode.ASSISTANT_INVALID_RESPONSE, ErrorCode.OUTPUT_TRUNCATED}:
            raise
        return ''
    return json.loads(told.content)['text'].strip()


async def _meant(grounded, command, topics, names, known=False, title='', complete=False, near=False, spare=0):
    """The names that say in another language what a topic says: [] unless one meaning is clearly ahead of all others.

    known: only what the topic says word for word or by the dictionaries.
    complete: no name that leaves a word of the topic out. "Test Cases" are not the "ca kiểm thử hệ thống".
    spare: as many words of the topic may stay open with it: "đội" where the dictionaries call a "team" a "nhóm".
    near: the question names one thing and nothing else, so a name far ahead of the others will do.
    """
    groups, (whole, terms) = {}, _meanings()
    for name in names:
        if _english(name):
            groups.setdefault(_english(name), []).append(name)
    for said_before in (frozenset(), _glossed(re.sub(r'[\W\d_]+', ' ', title), whole, terms)):
        for topic in topics:
            if found := [name for group in groups.values() for name in group if _same(topic, name, whole, terms, said_before)]:
                return found
    # "Kiểm thử" is in half of the headings of a test report: being the nearest of them means nothing.
    glossed = [_glossed(group[0], whole, terms) for group in groups.values()]
    about = _glossed(re.sub(r'[\W\d_]+', ' ', title), whole, terms)
    topics = [topic for topic in topics if sum(_bag(topic) < names for names in glossed) < 3]
    if known or not topics or not groups or len(groups) > _MAX_NAMES:
        return []
    first = [re.sub(r'\s*\([^)]*\)', '', group[0]).strip() or group[0] for group in groups.values()]
    vectors = await _compared(grounded, command, [*topics, *first])
    if vectors is None:
        return []
    for said, topic in zip(topics, vectors):
        scores = sorted(((cosine(topic, vector), index) for index, vector in enumerate(vectors[len(topics):])), reverse=True)
        ahead = scores[0][0] - (scores[1][0] if len(scores) > 1 else 0)
        group = list(groups.values())[scores[0][1]]
        if scores[0][0] >= _SURE and ahead >= _AHEAD or near and scores[0][0] >= _NEAR and ahead >= _WELL_AHEAD and not known_elsewhere(said, _bags(group[0], whole, terms), whole, terms):
            left = _spoken(said, whole, terms) - about - frozenset().union(*_bags(group[0], whole, terms))
            # A word in many names, as "kiểm thử" in a test report, tells none of them apart.
            if complete and len(left) > spare and _bags(group[0], whole, terms) and sum(left <= name for name in glossed) < 3:
                continue
            return group
    if near and (english := await in_english(grounded, command, topics[0])) and (told := await _compared(grounded, command, [english])):
        # "Thẻ người lớn" is as near to the "School card" as to the "Adult card", an "adult card" is not.
        scores = sorted((((cosine(vectors[0], vector) + cosine(told[0], vector)) / 2, index) for index, vector in enumerate(vectors[len(topics):])), reverse=True)
        if scores[0][0] >= _BOTH_SURE and (len(scores) < 2 or scores[0][0] - scores[1][0] >= _AHEAD):
            return list(groups.values())[scores[0][1]]
    return []


# ---- the parts of a document ----
_CHANGES = re.compile(r'^(?:record of changes?|change (?:log|history)|revision history|version history|(?:table of )?contents|references?|bibliography)$', re.I)
_DEFINED = re.compile(r'^(?:[•*–-]\s*)?(?P<label>[A-Z][^:.|()]{2,50}?)(?: \([^()]*\))?: (?P<text>\S.{24,})$')
_NOUN = re.compile(r'(?<![\w.,/])(\d[\d,.]*\d|\d)\s+((?:[a-z][a-z-]*\s+){0,3}?[a-z][a-z-]*s)\b')
_LEAST = re.compile(r'\b(?:at least|at most|average|per|up to|minimum|maximum|below|under|over|more than|less than|every|each|removed|pending)\b', re.I)
_MEASURE = re.compile(r'(?:[A-Z]{3}|[$€£₫~<>≤≥])?\s*\d')  # "GBP 15", "9 square metres": no names.
# "Platform 306 and Notification 30 unit tests": the figure of one of them.
_ONES_OWN = re.compile(r'(?:\S\s+[A-Z][\w-]*|^[A-Z]{2,})\s+$')
_WHOLE = re.compile(r'\b(?:in total|(?:a|the) total of|in all|altogether|overall)\b', re.I)
_FIGURE = re.compile(r'\d[\d.,]*')
_ORDER = re.compile(r'^\d+[.)]\s+(?=\D)')
_TOTAL = re.compile(r'(?:grand )?total|sum|overall', re.I)


def _quoted(text):
    return ' '.join(text.replace('“', '"').replace('”', '"').split())


@dataclass(frozen=True)
class _Part:
    """A heading with everything below it."""
    section: _Section
    text: object


def _parts(hits):
    found = [_Part(section := _Section(rows[0].title or '', path[-1], path[:-1], tuple(rows), len(path)), _written(section))
             for (_, path), rows in _outline(hits).items()]
    return [part for part in (*found, *(_Part(*one) for one in inner_sections(hits)))
            if not any(_CHANGES.match(caption(label)) for label in (*part.section.above, part.section.label)) or len(found) < 2]


def _where(hits):
    path = _path(hits[0])
    return f'“{_quoted(path[-1])}”' if path else 'tài liệu'


def _lines(part):
    position = 0
    for line in part.text.value.splitlines(keepends=True):
        if line.strip():
            start = position + line.find(line.strip())
            yield start, line.strip()
        position += len(line)


def _tables(part):
    """[(first line, [(start, line, {column: value})])] for each table of a part."""
    found, last = [], None
    for start, line in _lines(part):
        cells = [cell.partition(': ')[::2] if ': ' in cell else (cell.rstrip(':'), '') for cell in line.split(' | ')]
        if len(cells) < 2 or ': ' not in line:
            last = None if ' | ' not in line else last
            continue
        names = [name for name, _ in cells]
        if last != names:
            found.append([])
            last = names
        found[-1].append((start, line, dict(cells)))
    return found


def _counts(table, column):
    """The column holds a figure in most rows."""
    return sum(bool(_FIGURE.fullmatch(cells.get(column, ''))) for _, _, cells in table) > len(table) / 2


def _tallies(table):
    """A table that counts something ("Lifts", "Participants", a total): its rows are buildings or sessions, not what is counted."""
    return any(_TOTAL.fullmatch(next(iter(cells.values()), '')) for _, _, cells in table) or any(
        _counts(table, column) and re.fullmatch(r'(?:[A-Za-z-]+ )?[A-Za-z-]{2,}[^s\W]s', column) for column in list(table[0][2])[1:])


# ---- answers ----
def _several(lead, asked, count):
    """What a count says to somebody who named a number."""
    if asked.claimed is None or asked.kind == 'LIST' and asked.claimed == count:
        return lead[:1].upper() + lead[1:]
    return f'Đúng, {lead}' if asked.claimed == count else f'Không phải {asked.claimed}, {lead}'


def _named(asked, name=''):
    """The thing asked about in Vietnamese, also when it was typed in English ("testcase")."""
    from app.features.assistant.document_summary import _HEADINGS, _PHRASES
    if any(not char.isascii() for char in asked.topics[0]):
        return asked.topics[0]
    known = next((meaning for names in (_PHRASES, _HEADINGS) for english, meaning in names.items() if _english(english) == _english(name)), '')
    known = re.sub(r'^(?:Các|Những) ', '', known)
    return known[:1].lower() + known[1:] if known else 'mục'


def _counted_list(part, asked, items, numbered=True, name=''):
    """items: [(start, end, what is shown)]."""
    lead = f'tài liệu nêu {len(items)} {_named(asked, name)} ở “{_quoted(part.section.label)}”' if numbered else f'bảng ở “{_quoted(part.section.label)}” có {len(items)} dòng'
    shown = '\n'.join('- ' + _ORDER.sub('', _quoted(said)) for _, _, said in items)
    quotes = [quote for start, end, _ in items for quote in _quotes(part.text, start, end)][:28]
    return [(quotes[0].hit, f'{_several(lead, asked, len(items))}:\n{shown}', quotes)] if quotes else None


def _views(hits, parts, counted):
    """{name: [(rank, part, items, whether they are what the name says)]}: the lists of a document by heading, opening line and column."""
    views = {}

    def add(name, rank, part, items, numbered=True):
        if name and len(items) > 1:
            views.setdefault(name, []).append((rank, part, items, numbered))
    inner = {part.section.label for part in parts if not any(_path(hit)[part.section.depth - 1:part.section.depth] == (part.section.label,) for hit in part.section.hits)}
    for part in parts:
        name = caption(part.section.label)
        if part.section.label in inner:
            continue
        own = [other for other in parts if other.section.label in inner and other.section.above[-1:] == (part.section.label,) and other.section.hits[0].document_id == part.section.hits[0].document_id
               and set(map(id, other.section.hits)) <= set(map(id, part.section.hits))]
        placed = [(at, at + len(one.section.label), one.section.label) for one in own if (at := part.text.value.find(one.section.label)) >= 0]
        add(name, 1, part, placed)
        # The headings below this one are counted; asked to list them, what they say tells more.
        below = [other.section.label for other in parts if other.section.above == (*part.section.above, part.section.label) and other.section.label not in inner] if counted else ()
        opened = [(at, part.text.value.find('\n', at + len(label) + 1), label) for label in below if (at := part.text.value.find(label)) >= 0]
        add(name, 1, part, [(at, end if end > 0 else len(part.text.value), label) for at, end, label in opened])
        for table in _tables(part):
            rows = [row for row in table if not _TOTAL.fullmatch(next(iter(row[2].values()), ''))]
            if not (counted and _tallies(table)):
                add(name, 3, part, [(start, start + len(line), line) for start, line, _ in rows], False)
            groups = {}
            for column in rows[0][2] if rows else ():
                upper, _, lower = column.partition(' / ')
                groups.setdefault(upper, []).append(lower)
                values = dict.fromkeys(cells[column] for _, _, cells in rows if column in cells and re.search(r'[^\W\d_]{2}', cells[column]))
                if len(values) >= max(2, .6 * len(rows)) and not all(_MEASURE.match(value) for value in values):
                    add(column, 2, part, [(start, start + len(line), value) for value in values for start, line, cells in [next(row for row in rows if row[2].get(column) == value)]])
            for upper, lower in groups.items():
                add(upper, 2, part, [(rows[0][0], rows[0][0] + len(rows[0][1]), one) for one in lower if one])
    for one in _lists(hits):
        if one.kind in ('row', 'heading', 'named') or one.text is None:
            continue
        part = _Part(_Section(one.hits[0].title or '', one.above[-1] if one.above else one.hits[0].title or '', one.above[:-1], one.hits, len(one.above)), one.text)
        items = [(item.start, item.end, f'{item.code}: {item.text}' if item.code else item.text) for item in one.items]
        for rank, title in enumerate(one.titles):
            add(title.rstrip(':'), 0 if rank == 0 and len(one.titles) > 1 else 2, part, items)
    return views


async def _list_answer(grounded, command, asked, hits, parts, title):
    views = _views(hits, parts, asked.kind == 'COUNT')

    def chosen(names):
        found = sorted(((view, name) for name in names for view in views[name]), key=lambda row: (row[0][0], len(row[0][1].text.value)))
        # A table stands below several headings, the nearest of them first.
        best = list({tuple(said for _, _, said in view[2]): (view, name) for view, name in reversed(found) if view[0] == found[0][0][0]}.values())
        return best[0] if len(best) == 1 else None
    # "Các kiểm thử" are the "Testing Types", not the two rows of a column "Test".
    picked = chosen([*await _meant(grounded, command, [f'loại {topic}' for topic in asked.topics], list(views), known=True),
                     *await _meant(grounded, command, asked.topics, list(views), title=title, complete=asked.kind == 'COUNT')])
    if not picked:
        return None
    (_, part, items, numbered), name = picked
    if asked.kind == 'COUNT' or sum(len(said) for _, _, said in items) > 2300:
        # "Unit test (developers): each handler …": the name of the point is what is counted. A row is known by its first two cells.
        items = [(start, end, ' | '.join(said.split(' | ')[:2]) if ' | ' in said else label['label'] if (label := _DEFINED.match('- ' + said)) else re.split(r'(?<=[a-z0-9)])[.;](?:\s|$)|\n', said, maxsplit=1)[0]) for start, end, said in items]
    return _counted_list(part, asked, items, numbered, name)


def _figures(part, nouns):
    """[(figure, start, end)] a part gives for one of these nouns: the total of its table, else what its sentences state."""
    totals, stated = [], []
    for table in _tables(part):
        for start, line, cells in table:
            if _TOTAL.fullmatch(next(iter(cells.values()), '')):
                totals += [(value, start, start + len(line)) for name, value in cells.items() if name in nouns and re.fullmatch(r'\d[\d.,]*', value)]
    if totals:
        return totals
    for start, line in _lines(part):
        if ' | ' in line:
            continue
        for sentence in re.finditer(r'\S.*?(?:[.;](?=\s)|$)', line):
            stated.append([(match[1], start + sentence.start(), start + sentence.end()) for match in _NOUN.finditer(sentence[0])
                       if any(re.fullmatch(rf'(?:[a-z-]+ )?{re.escape(noun)}', ' '.join(match[2].split())) for noun in nouns)
                       and not _LEAST.search(sentence[0][max(0, match.start() - 25):match.end() + 12])
                       and not _ONES_OWN.search(sentence[0][:match.start()])])
    # "In total 74 lifts" before "Tower A has 22 lifts, Tower B has 18 lifts".
    whole = [found for found in stated if any(_WHOLE.search(part.text.value[start:end]) for _, start, end in found)]
    single = [found for found in stated if len({value for value, _, _ in found}) == 1]
    return [one for found in whole or single or stated for one in found]


def _within(topics, nouns, parts):
    """({nouns}, [parts]) for a thing named together with its part: "ca kiểm thử hệ thống" are the "Test cases" of "5.3 System Test"."""
    whole, terms = _meanings()
    for said in (_spoken(topic, whole, terms) for topic in topics):
        found = [(noun, part) for noun in nouns for part in parts if any(
            thing | place == said and place - thing for thing in _bags(noun, whole, terms) for place in _bags(caption(part.section.label), whole, terms))]
        if found:
            return {noun for noun, _ in found}, list({id(part): part for _, part in found}.values())
    return set(), []


async def _state_answer(grounded, command, asked, parts):
    """"Có ca nào bị fail không": what the column "Failed" of each table counts, its total or else row by row."""
    whole, terms = _meanings()
    states = {name for state, names in dict(failed='failed fail failure', passed='passed pass', pending='pending').items() if state == asked.state for name in names.split()}
    tables = {}
    for part in sorted(parts, key=lambda part: len(part.text.value)):  # The smallest part owns its table.
        for table in _tables(part):
            column = next((name for name in table[0][2] if _english(name) in states), None)
            if column and all(_FIGURE.fullmatch(cells.get(column, '')) for _, _, cells in table):
                tables.setdefault(table[0][1], (part, table, column))
    if not tables:
        return None
    any_state = {name for names in _STATES.values() for name in names.split('|')} | set(_STATES)
    things = {name for _, table, _ in tables.values() for name in table[0][2] if _counts(table, name) and name.casefold() not in any_state}

    async def named(topics):
        """The tables below the headings a topic means."""
        captions = {caption(part.section.label) for part in parts if any(row[0] is part or row[1][0][1] in part.text.value for row in tables.values())}
        found = set(await _meant(grounded, command, topics, list(captions)))
        return [part for part in parts if caption(part.section.label) in found]
    chosen = {name for name in things if any(_bag(topic) and any(_bag(topic) <= bag for bag in _bags(name, whole, terms)) for topic in asked.topics)}
    within, sure = await named(asked.place) if asked.place else None, True
    if not chosen:
        chosen, inside = _within(asked.topics, things, parts)
        if not chosen and (alike := await _meant(grounded, command, asked.topics, list(things))):
            chosen, sure = set(alike), False
        if not chosen and len(things) == 1 and (alike := await _compared(grounded, command, [asked.topics[0], *things])) and cosine(*alike) >= _LIKELY:
            chosen, inside, sure = things, await named(asked.topics), False  # The one thing the document counts so: "thang" are its "Lifts".
        within = inside or within
    if within is not None and (within or asked.place):
        tables = {line: row for line, row in tables.items() if any(row[0] is part or row[1][0][1] in part.text.value for part in within)}
    order = {id(part): index for index, part in enumerate(parts)}
    lines, quotes, figures = [], [], []
    for part, table, column in sorted(tables.values(), key=lambda row: order[id(row[0])]):
        if not chosen & set(table[0][2]):
            continue
        total = [row for row in table if _TOTAL.fullmatch(next(iter(row[2].values()), ''))]
        rows = total or table
        if len(rows) > 6:
            rows = [row for row in rows if row[2][column].strip('0.,')] or rows
        same = {cells[column] for _, _, cells in rows} == {'0'}
        if len(rows) > 12 and not same:
            return None
        said = '0' if same else rows[0][2][column] if total or len(rows) == 1 else '; '.join(f'{next(iter(cells.values()))}: {cells[column]}' for _, _, cells in rows)
        lines.append(f'- “{_quoted(part.section.label)}”: {_quoted(said)}')
        figures += [cells[column] for _, _, cells in rows]
        quotes += [quote for start, line, _ in rows for quote in _quotes(part.text, start, start + len(line))]
    if not lines or not quotes:
        return None
    thing = next(iter(chosen))
    what = f"{_named(Asked('COUNT', asked.topics), thing) if sure else f'“{thing}”'} {dict(failed='không đạt', passed='đạt', pending='chưa thực hiện')[asked.state]}"
    none = not any(value.strip('0.,') for value in figures)
    return [(quotes[0].hit, (f'Không có {what}. ' if none else '') + f'Tài liệu ghi số {what} theo từng mục:\n' + '\n'.join(lines), quotes[:28])]


async def _count_answer(grounded, command, asked, parts, known=False):
    """"Có bao nhiêu ca kiểm thử": the figure each part of the document states, or the one of the part asked about."""
    nouns = {}
    for part in parts:
        for table in _tables(part):
            for name in table[0][2]:
                if sum(bool(re.fullmatch(r'\d[\d.,]*', row[2].get(name, ''))) for row in table) > len(table) / 2:
                    nouns.setdefault(name, None)
        for _, line in _lines(part):
            if ' | ' not in line:
                for match in _NOUN.finditer(line):
                    said = match[2].split()
                    nouns.update(dict.fromkeys((' '.join(said[-2:]), said[-1])))
    meant = await _meant(grounded, command, asked.topics, list(nouns), known, complete=True)
    within = ()
    if not meant and not asked.place:
        meant, within = _within(asked.topics, nouns, parts)
        meant = sorted(meant)
    if not meant:
        return None
    same = {_english(name) for name in meant}
    wanted = {name for name in nouns if _english(name) in same}
    parts = within or parts
    if asked.place:
        named = {caption(part.section.label) for part in parts}
        places = set(await _meant(grounded, command, asked.place, list(named)))
        parts = [part for part in parts if caption(part.section.label) in places]
        if not parts:
            return None
    rows, several = {}, None
    # The smallest part that states a figure owns it: "5.1 Unit Test" rather than "5. Test Reports".
    for part in sorted(parts, key=lambda part: len(part.text.value)):
        found = {}
        for figure, start, end in _figures(part, wanted):
            found.setdefault(figure, (start, end))
        if len(found) == 1:
            (figure, (start, end)), = found.items()
            rows.setdefault(figure, (part, figure, _quotes(part.text, start, end)))
        elif found:  # Figures of its parts, or of different moments.
            several = several or (part, dict.fromkeys(found.values()))
    rows = list(rows.values())
    if not rows and several and len(several[1]) <= 3:
        part, places = several
        quotes = [quote for start, end in places for quote in _quotes(part.text, start, end)]
        return [(quotes[0].hit, f'Tài liệu viết ở “{_quoted(part.section.label)}”:\n' + '\n'.join(f'- {part.text.value[start:end]}' for start, end in places), quotes)] if quotes else None
    if not rows:
        return None
    order = {id(part): index for index, part in enumerate(parts)}
    rows.sort(key=lambda row: order[id(row[0])])
    what = _named(asked, meant[0])
    what = what if what != 'mục' else f'“{meant[0]}”'
    lead = ''
    if asked.claimed is not None:
        right = [row for row in rows if str(asked.claimed) in evidence_numbers(row[1])]
        rows = right or rows
        # A number the document gives for something else is not called wrong.
        lead = 'Đúng, ' if right else '' if any(str(asked.claimed) in evidence_numbers(part.text.value) for part in parts) else f'Không phải {asked.claimed}, '
    quotes = [quote for _, _, found in rows for quote in found][:28]
    if len(rows) == 1:
        return [(quotes[0].hit, f'{lead}“{_quoted(rows[0][0].section.label)}” ghi {rows[0][1]} {what}.', quotes)]
    listed = '\n'.join(f'- “{_quoted(part.section.label)}”: {figure}' for part, figure, _ in rows)
    return [(quotes[0].hit, f'{lead}{"t" if lead else "T"}ài liệu ghi số {what} theo từng mục:\n{listed}', quotes)]


# What may stand between a figure and its unit: "250, 500 and 1,000 users", "1–3 seconds", "30 (ba mươi) ngày".
_MORE_FIGURES = re.compile(r'^(?: ?\([^()\d]{2,40}\))?(?: ?(?:,|;|/|-|–|—|to|and|or|den|toi|va|hoac|hay)(?: (?:and|or|va|hoac))? ?\d[\d.,]*)*')


def _measure(names, said):
    return re.match(rf'(?:{names})(?= |$)', said) or re.match(rf'(?:{_plain(names)})(?= |$)', said)


def _unit(place):
    """How documents write the unit of the question; None for "tính năng", which measures nothing."""
    said = ' '.join(place)
    return next((other or re.escape(_plain(name[0])) for names, other in _MEASURES.items() if (name := _measure(names, said))), None)


def _measured(line, wanted, unit):
    """The line has the figure with what it measures: "500 ms", "USD 85", "30 seconds" for "30 giây", "Size (MB): 250"."""
    known = _unit(unit) or re.escape(_plain(' '.join(unit)))
    line = _plain(line.casefold().replace('²', '2').replace('³', '3').replace('°', ' '))
    for match in _FIGURE.finditer(line):
        if wanted & evidence_numbers(match[0].rstrip('.,')):
            behind = _MORE_FIGURES.sub('', line[match.start() + len(match[0].rstrip('.,')):]).lstrip(' -')
            before = line[:match.start()].rstrip(' (')
            column = before.rpartition(' | ')[2] if ' | ' in line and before.endswith(':') else ''
            if (re.match(rf'(?:{known})(?![^\W_])', behind) or re.search(rf'(?<![^\W_])(?:{known})$', before) or '%' in known and '%' in (behind[:1], *column[-3:])
                    or re.search(rf'(?<![^\W_])(?:{known})(?![^\W_])', column)):
                return True
    return False


def _number_answer(asked, hits, named):
    """"1448 là gì": the sentences and cells that hold the figure, however it is written ("1,448"). None when there are too many."""
    wanted, found = evidence_numbers(asked.topics[0]), []
    for hit in hits:
        for line in hit.content.splitlines()[1:]:
            if not wanted & evidence_numbers(line) or asked.place and not _measured(line, wanted, asked.place):
                continue
            if ' | ' in line:
                cells = [cell.partition(': ') for cell in line.split(' | ')]
                held = [f'{name}: {value}' for name, _, value in cells if wanted & evidence_numbers(value)]
                found.append((1, hit, line, f"{cells[0][0]}: {cells[0][2]} | {' | '.join(one for one in held if one != ': '.join(cells[0][::2]))}".rstrip(' |')))
            else:
                sentence = next((one for one in re.split(r'(?<=[.!?])\s+(?=[A-ZĐÀ-Ỹ])', line.strip()) if wanted & evidence_numbers(one)), line.strip())
                found.append((0, hit, sentence, sentence))
    unique = list({said: (rank, hit, quote, said) for rank, hit, quote, said in found}.values())
    if not unique or len(unique) > 8:
        return None if unique else []
    unique.sort(key=lambda row: row[0])
    rows = unique[:4]
    inner = [part for part in _parts(hits) if part.section.hits]
    lines = []
    for _, hit, quote, said in rows:
        # The smallest part of the document the sentence stands in.
        place = min((part for part in inner if quote in part.text.value and any(one is hit for one in part.section.hits)), key=lambda part: len(part.text.value), default=None)
        lines.append((f'“{_quoted(place.section.label)}”' if place else _where([hit]), said))
    text = '\n'.join(f'Ở {place}:\n{said}' for place, said in lines)
    return [(rows[0][1], f'Tài liệu nhắc tới {named} như sau.\n{text}', [EvidenceQuote(hit, quote) for _, hit, quote, _ in rows])]


@dataclass(frozen=True)
class Found:
    shown: tuple = ()  # [(section, its text)]: parts of the document to show whole.
    rows: tuple = ()   # [(hit, text, quotes)]: an answer the server wrote.


async def _definitions(grounded, command, asked, parts, headed):
    """"Kiểm thử đơn vị là gì" is answered by "• Unit test (developers): each handler is tested in isolation"."""
    lines = {}
    for part in parts:
        for start, line in _lines(part):
            if ' | ' not in line and (match := _DEFINED.match(line)):
                lines.setdefault(match['label'], {})[line] = part, start
    # "Test objective: …" under every type of test defines nothing.
    single = {label: next(iter(found.items())) for label, found in lines.items() if len(found) == 1}
    names = [name for name in await _meant(grounded, command, asked.topics, [*single, *headed]) if name in single]
    if len(names) != 1:
        return None
    line, (part, start) = single[names[0]]
    quotes = _quotes(part.text, start, start + len(line))
    return [(quotes[0].hit, f'Tài liệu viết ở “{_quoted(part.section.label)}”:\n{line}', quotes)] if quotes else None


_IN_WORDS = '|'.join(('muoi', 'lam', 'tram', *map(_plain, _NUMBERS), 'one two three four five six seven eight nine ten eleven twelve [a-z]+teen [a-z]+ty hundred half'.replace(' ', '|')))


_TIMES = {'nghin': 3, 'ngan': 3, 'k': 3, 'trieu': 6, 'tr': 6, 'ty': 9, 'ti': 9}


def _same_amount(asked):
    """"10 triệu" is written "10.000.000 đồng" in another document, and the other way round."""
    amount, times = Decimal(min(evidence_numbers(asked.topics[0]), key=len)), _TIMES.get(_plain(asked.place[0]))
    if times:
        return [replace(asked, topics=(format((amount * 10 ** times).quantize(Decimal(1)), 'f'),), place=asked.place[1:])]
    return [replace(asked, topics=(format((amount / 10 ** power).normalize(), 'f'),), place=(name, 'đồng')) for name, power in (('tỷ', 9), ('triệu', 6), ('nghìn', 3))
            if amount >= 10 ** power and _plain(asked.place[-1]) in ('dong', 'vnd', 'd')]


def _figure_answer(asked, hits, question):
    """The figure in each document that has it; nothing for certain when it stands in many places."""
    documents = {}
    for hit in hits:
        documents.setdefault(hit.document_id, []).append(hit)
    known = asked.place and _unit(asked.place)
    # "653 hàm xử lý" are "653 handlers".
    for wanted in (asked, *(_same_amount(asked) if known else (replace(asked, place=()),) if asked.place else ())):
        unit = r'\s+'.join([r'[^\W_]+'] * len(asked.place)) if wanted.place or known else ''
        written = unit and re.search(rf'{re.escape(asked.topics[0])}\s*(?:%|{unit})', question)  # "85 dB" as it was typed.
        found = [_number_answer(wanted, own, f'“{written[0]}”' if written else f'số {asked.topics[0]}') for own in documents.values()]
        if None in found or sum(map(bool, found)) > 3:
            return None
        if any(found):
            return [row for rows in found for row in rows]
    if known and not any(re.search(rf'(?<![^\W_])(?:{_IN_WORDS}) (?:{known})(?![^\W_])', _plain(hit.content.casefold())) for hit in hits):
        raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)  # "30 ngày" is not what "30 associations" says.
    return None


async def topic_answer(grounded, command, question, hits):
    """Found, or None when the question names nothing in the document for certain."""
    everything = hits
    asked = asked_for(question, hits)
    if not asked:
        return None
    asked, hits = asked
    if not hits:
        return None
    if asked.kind == 'FIGURE':
        rows = _figure_answer(asked, hits, question)
        return Found(rows=tuple(rows)) if rows else None
    foreign = other_documents(hits)
    hits = tuple(hit for hit in hits if hit.external_document_id in foreign)
    if len(foreign) != 1:
        return None
    parts, title = _parts(hits), hits[0].title or ''
    headed = {}
    for part in parts:
        headed.setdefault(caption(part.section.label), []).append(part)
    rows = None
    if asked.kind == 'STATE':
        if rows := await _state_answer(grounded, command, asked, parts):
            return Found(rows=tuple(rows))
        # No table counts it: "bao nhiêu mã lỗi" are the error codes.
        if not (asked := asked_for(question, everything, states=False)):
            return None
        asked = asked[0]
    if asked.kind in ('COUNT', 'LIST'):
        if asked.kind == 'COUNT':  # "200 test cases" says more than how many headings stand below "4. Test Cases".
            rows = await _count_answer(grounded, command, asked, parts, known=True)
        if not rows and not asked.place:
            rows = await _list_answer(grounded, command, asked, hits, parts, title)
        if asked.kind == 'COUNT':
            rows = rows or await _count_answer(grounded, command, asked, parts)
            return Found(rows=tuple(rows)) if rows else None
    elif asked.kind == 'MEANING':
        rows = await _definitions(grounded, command, asked, parts, list(headed))
    if rows:
        return Found(rows=tuple(rows))
    # Asked for a list there is none of, a part that is only about something alike is no answer.
    found = [part for name in await _meant(grounded, command, asked.topics, list(headed), asked.kind == 'LIST', title, near=asked.kind == 'SHOW' and bool(_EXPLAIN.search(question.casefold()))) for part in headed[name]]
    # "Chức vụ của Minh Khoa Lê" asks about a person, not for the "Contacts" the name stands in.
    found = [part for part in found if all(name in part.section.label for name in _PROPER.findall(question))]
    found = [part for part in found if not any(other is not part and part.section.above[:len(other.section.above) + 1] == (*other.section.above, other.section.label) for other in found)]
    return Found(shown=tuple((part.section, part.text) for part in found)) if 0 < len(found) <= 2 else None
