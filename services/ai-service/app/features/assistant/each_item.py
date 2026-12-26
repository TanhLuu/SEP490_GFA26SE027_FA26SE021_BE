"""Each thing of a list with what the document says about it: "nêu chi tiết từng loại vé", "mục tiêu của từng loại kiểm thử".

A list only names its things. What is said about them stands below headings of their own, behind the names or in the other columns
of a table, and a small model leaves one of them out, mixes two up or repeats the names. Here the server finds the list, takes the
text of every thing and, when one point is asked for, the line or the column that gives it; a model at most translates. A list or
a point that the document does not have for certain is left to the reader.
"""
from dataclasses import dataclass
from itertools import takewhile
import re
import unicodedata

from app.core.vietnamese_policy import fold, vietnamese_word
from app.features.assistant.document_lists import _lists
from app.features.assistant.grounded_reader import _compared, other_documents
from app.features.assistant.numbered_sections import _cut, _display, _outline, _quotes, _Section, _sliced, _written, caption, inner_sections
from app.features.assistant.translated_topics import (
    _AHEAD, _AROUND, _bag, _bags, _CHANGES, _meanings, _meant, _NUMBER, _parts, _plain, _quoted, _same, _several, _SURE, _tables, _TOTAL, asked_for, _BOTH_SURE, in_english, known_elsewhere, Wording)
from app.features.execution.embeddings import cosine

_NAMED = .6  # How alike a heading must be to take a topic away from a list.
_ABOUT, _APART = .5, .12  # How alike a topic and a list with the names of its things are, and how far ahead of the next list.
_ROOM, _FOREIGN_ROOM, _LEAST_ROOM = 3300, 2600, 90  # Characters of all things together; the least that says something about one.
_MAX_ROWS, _MAX_QUOTES, _MAX_POINT = 40, 28, 5  # A point is a few words, more of them ask for something else.
# How alike a point is with a label, or with the label and what stands behind it, and how far ahead: by itself, and together with its translation.
_LABEL_ALONE, _LABEL_SURE, _LABEL_AHEAD, _LABEL_BOTH, _BOTH_AHEAD = .7, .66, .05, .59, .06

# ---- the question ----
_EVERY, _ALL = 'từng|mỗi', rf'(?:tất cả|toàn bộ)(?: các| những)?|các|những|(?:cả )?{_NUMBER}'
_DETAILED = ('một cách chi tiết|chi tiết hơn|chi tiết|cụ thể hơn|cụ thể|rõ ràng|rõ hơn|cho rõ|làm rõ|rõ|kỹ hơn|kĩ hơn|kỹ(?! thuật| năng)|kĩ(?! thuật| năng)|sâu hơn|cặn kẽ|tường tận|'
             'giải thích|diễn giải|mô tả|phân tích|thuyết minh|giới thiệu|trình bày')
_TOLD = 'là gì|là sao|là như thế nào|là thế nào|như thế nào|thế nào|ra sao|(?:gồm|bao gồm|có|gồm có|nói|nói về|viết|quy định)(?: những)? gì|làm(?: những)? gì'  # Asks for everything about a thing.
_LASTS = 'kéo dài|diễn ra|được tổ chức|tổ chức|bắt đầu|kết thúc|nằm|hết|mất|tốn|dài|rộng|cao|nặng|sâu|được tính|tính|rơi vào|có hiệu lực|phải trả|phải nộp|phải đóng'  # "… của từng chức vụ kéo dài bao lâu".
_DOES = _LASTS + '|chứa|đựng|lưu|dùng|họp|học|tập|thi|mở cửa|đóng cửa|mở|đóng|thu hoạch|kiểm tra|dọn|làm việc|làm|hoạt động|ở|giữ|nhận|bán|giao|dạy|bảo hiểm|bao phủ|chi trả|hỗ trợ|phục vụ|yêu cầu'
_VALUED = 'là bao nhiêu|bao nhiêu|là những ai|là ai|là những gì|là bao lâu|bao lâu|là ở đâu|ở đâu|là khi nào|khi nào'
_FORMS = {name: {True: re.compile(pattern), False: re.compile(_plain(pattern))} for name, pattern in dict(
    EACH=rf'(?<!\w)(?:(?P<every>{_EVERY})|{_ALL}) (?=[^\W\d])', DETAILED=rf'(?<!\w)(?:{_DETAILED})(?!\w)',
    LINK=r'(?P<aspect>.*?)(?:(?:^| )(?P<link>của|cho|ở|trong|đối với|với|dành cho|về|theo))?', ASKED=rf'(?P<topic>.+?)(?: (?:(?P<told>{_TOLD})|{_VALUED}))?', LASTS=rf'(?P<topic>.+?)(?: (?:{_LASTS}))? (?:{_VALUED})',
    OFTEN=rf'(?P<topic>.+?) (?:(?:phải |được |cần |sẽ )?(?:{_DOES})(?: .+?)? )?(?:thì )?(?:bao lâu|mấy ngày|mấy tuần|mấy tháng)(?: thì)?(?: .+?)? (?:một|1) lần',  # "Từng khu vực bao lâu dọn một lần".
    # "Mỗi giai đoạn kéo dài bao lâu", "từng cuộc họp diễn ra vào ngày nào": what is asked for stands in the question word.
    ACTS=rf'(?P<topic>.+?) (?:phải |được |cần |sẽ |thường |đều )?(?:{_DOES})(?: (?:vào|trong|ở|tại|lúc|từ))? (?:(?P<hour>(?:(?<=lúc )|(?<=từ )|(?<=vào )|(?<=bắt đầu )|(?<=kết thúc )|(?<=mở cửa )|(?<=đóng cửa ))mấy giờ)|(?P<long>bao lâu|(?:mấy|bao nhiêu) (?:giây|phút|giờ|tiếng|ngày|tuần|tháng|năm))|(?P<day>(?:vào )?(?:ngày nào|thứ mấy|hôm nào))|(?P<when>khi nào|lúc nào|bao giờ|mấy giờ)|(?P<where>ở đâu|đâu|chỗ nào|nơi nào)|(?P<room>phòng nào)|(?P<floor>tầng nào|tầng mấy)|(?:bao nhiêu|mấy) (?P<count>.+))',
    REFUSES=rf'(?P<topic>.+?) (?P<aspect>(?:không|chưa) (?:được |phải |cần )?(?:{_DOES})(?: .+?)??) (?:những gì|cái gì|gì|những ai|ai|loại nào)',  # "Từng gói không bảo hiểm những gì".
    # "Từng hạng gia hạn khi nào": which words are the thing and which the point, the lists of the document say.
    SPLIT=rf'(?P<words>\w+(?: \w+){{1,7}}?)(?: (?:vào|lúc|từ|ở|tại|trong|hết|là))? (?:{_VALUED}|mấy giờ|lúc nào|bao giờ|(?:vào )?ngày nào)', MUST=r'^(?:phải|được|cần|sẽ|thường|đều|thì|có) ',
    WHAT=rf'(?P<topic>.+?) (?:(?:sẽ|thì|đều|phải|được|cần) )?(?P<aspect>(?:{_DOES})(?: \w+)??)(?: (?:cho|ở|vào|tại|với|về))? (?:những gì|cái gì|gì|những đâu|đâu|những ai|ai)',  # "Từng loại bảo hiểm chi trả cho những gì".
    CASE=r'(?P<topic>.+?) (?:khi|nếu|lúc) (?P<aspect>.+?)(?: thì)?',  # "Từng nhóm hóa chất khi bị đổ thì làm gì".
    ONE=rf'(?<!\w)từng (?=[^\W\d])|(?<!\w)mỗi (?!(?:giây|phút|giờ|tiếng|ngày|đêm|tuần|tháng|quý|năm|kỳ|ca|buổi|lần|lượt|người|chiếc|cái|suất|xe|bữa)\b)(?=[^\W\d])|(?<!\w)(?:các|những) .+ (?:{_VALUED}|(?:mấy|bao nhiêu) \w+)$',
    CHOSEN=r'(?<!\w)(?:(?<!thế )(?<!khi )nào|nhất|hơn|trừ|ngoài|chỉ|không|chưa|so sánh|tổng)(?!\w)',  # "Khu nào đông nhất trong từng đợt" wants one of them.
    HAS=r'(?P<topic>.+?) (?:có|gồm|cần|phải có|được|với) (?P<aspect>.+?)(?: là)? (?:gì|nào|những gì|bao nhiêu|như thế nào|thế nào|ra sao|bao lâu)',
    NUMBER=r'(?P<topic>.+?) (?:có|gồm|cần|phải có|được|học) (?:bao nhiêu|mấy) (?P<aspect>.+)',  # "Mỗi giấy tờ cần mấy bản".
    # "Liệt kê đầy đủ các loại vé" wants every name, "đặc điểm của từng loại vé" whatever is said about them.
    NAMES=r'\b(?:liệt kê|kể tên|kể ra|kể|danh sách|nêu tên|tên)\b', FIRM=r'\b(?:chi tiết|cụ thể|rõ hơn|kỹ hơn|kĩ hơn|giải thích|mô tả|phân tích)\b',
    OTHER=r'(?:tổng|vì sao|tại sao|khi nào|bao giờ|bao nhiêu|mấy|nếu|so sánh|sự khác)\b',  # No point of a single thing.
    # "Mỗi tháng trả bao nhiêu", "thuê trong 8 tuần", "mấy nhân viên mỗi ca": how often or how much, no list of things.
    SPAN=r'(?:giây|phút|giờ|tiếng|ngày|đêm|tuần|tháng|quý|năm|kỳ|km|kg|ký|cân|tấn|lít|mét|mét vuông|mét khối|đồng)\b', TURN=r'(?:ca|buổi|lần|lượt|người|chiếc|cái|suất|xe|bữa)\b',
    MONEY=r'(?:mức |chi |học |lệ |hội )?phí|(?:mức |đơn )?giá(?: tiền| vé| thuê| bán)?|(?:số |tiền |mức )?lương|số tiền|tiền (?:công|vé|cọc|thuê)', PAID=r'\d[\d.,]* ?(?:đồng|đ|k|nghìn|ngàn|triệu|tỷ|vnđ|vnd|usd|gbp|eur|%)(?!\w)|[$€£₫]|(?:usd|gbp|eur|vnd) ?\d|miễn phí|không (?:thu|mất|phải)',
    WHOLE=r'(?:nội dung|thông tin|đặc điểm|chi tiết|phần|ý|các ý)', DOING=r'(?:nhiệm vụ|vai trò|chức năng|công dụng|tác dụng|công việc|ý nghĩa|mục đích)').items()}
_ASKED_BY = dict(hour='giờ', long='thời lượng', day='ngày', when='thời gian', where='địa điểm', room='phòng', floor='tầng')
# One point in several words: a question says "cách làm", the document "Kỹ thuật" or "Technique".
_ALIKE = tuple(tuple(words.split('|')) for words in (
    'kỹ thuật|phương pháp|cách làm|cách thực hiện|cách thức|cách tiến hành', 'lưu ý|chú ý|ghi chú|lưu ý đặc biệt|điểm cần lưu ý', 'nhiệm vụ|công việc|trách nhiệm|việc phải làm',
    'phí|giá|chi phí|giá tiền|mức phí|mức giá|số tiền', 'điều kiện|yêu cầu', 'trang phục|quần áo|đồng phục', 'thời gian|thời lượng', 'địa điểm|vị trí|nơi đặt|chỗ đặt',
    'tần suất|chu kỳ|định kỳ|số lần', 'mục tiêu|mục đích', 'quyền lợi|quyền|lợi ích|ưu đãi', 'tiêu chí|tiêu chuẩn', 'tác dụng phụ|phản ứng phụ', 'lý do|nguyên nhân'))


# What the things of a list, or a point about them, are called in English: the last word of "Recovery Phases" or "Annual fee" says it.
_HEADS = {name: meanings.split('|') for name, meanings in (pair.split('=') for pair in (
    'phase=giai đoạn|pha;stage=giai đoạn|chặng;step=bước;tier=hạng|cấp|bậc;grade=hạng|bậc|cấp|lớp;rank=hạng|cấp bậc;level=mức|cấp|mức độ|cấp độ|trình độ;class=lớp|hạng;'
    'committee=ủy ban|ban|tiểu ban;board=ban|hội đồng;department=phòng ban|phòng|ban|bộ phận;division=phòng ban|bộ phận;team=đội|nhóm|tổ|ban;group=nhóm;crew=đội|tổ;role=vai trò;position=chức vụ|vị trí|chức danh;'
    'type=loại|kiểu;kind=loại|kiểu;category=nhóm|loại|hạng mục|danh mục;package=gói;pass=vé|loại vé;ticket=vé|loại vé;card=thẻ|loại thẻ;area=khu|khu vực;zone=khu|khu vực|vùng;region=khu vực|vùng;room=phòng;hall=hội trường|sảnh;'
    'route=tuyến|tuyến đường;trail=tuyến|cung đường;tour=chuyến|chuyến đi;trip=chuyến|chuyến đi;course=khóa học|khóa|môn học;lesson=bài học|bài;session=buổi;workshop=hội thảo;event=sự kiện;activity=hoạt động;meeting=cuộc họp|buổi họp;'
    'branch=chi nhánh;office=văn phòng|chi nhánh;service=dịch vụ;product=sản phẩm;machine=máy|loại máy;device=thiết bị;tool=công cụ|dụng cụ;vehicle=xe|loại xe|phương tiện;risk=rủi ro;incident=sự cố;problem=vấn đề|sự cố;issue=vấn đề;rule=quy định|quy tắc;duty=nhiệm vụ;'
    'award=giải thưởng|giải;prize=giải thưởng|giải;member=hội viên|thành viên;sponsor=nhà tài trợ;supplier=nhà cung cấp;partner=đối tác;booth=gian hàng;stall=gian hàng;floor=tầng;building=tòa nhà;shift=ca|ca làm;season=mùa;'
    'loan=khoản vay|loại vay;vaccine=vắc xin;medicine=thuốc;disease=bệnh;exercise=bài tập;dish=món|món ăn;plant=cây|loại cây;animal=con vật|động vật;reason=lý do;cause=nguyên nhân;method=phương pháp;option=phương án|lựa chọn;'
    'fee=phí|mức phí;price=giá|mức giá;cost=chi phí;salary=lương|mức lương;renewal=gia hạn;benefit=quyền lợi;deadline=hạn chót|hạn;duration=thời lượng;penalty=mức phạt|phạt').split(';'))}
_POINT_ENDS = r' (?:khi (?:làm|thực hiện|tiến hành|dùng|sử dụng|tham gia|pha|chạy)|cụ thể|chính|riêng|cần thiết|đi kèm|kèm theo|tương ứng)$'


@dataclass(frozen=True)
class _Asked:
    topics: tuple    # The readings of what the things are, the most likely one first.
    points: tuple    # What is asked about each of them; none for everything.
    said: str        # The things in the words of the question.
    accented: bool = True
    read: bool = False  # The point is read out of the question word: the question does not name it.
    every: bool = False  # "Từng": all of them are wanted, however the answer calls them.


def asked_each(question, hits):
    """(_Asked, its wording), or None when the question does not ask about every thing of a list."""
    wording = Wording(re.sub(r',\s*(?:và\s)?', ' và ', question), hits)
    form = {name: patterns[wording.accented] for name, patterns in _FORMS.items()}
    text = wording.bare()
    text = re.sub(r'(?: được| duoc)? (?:không|khong)$', '', text) if re.search(r'\b(?:có thể|co the|giúp|giup|được không|duoc khong)\b', text) else text  # "Bạn có thể nói … không".
    found = sorted(form['EACH'].finditer(text), key=lambda match: not match['every'])
    for match in found:
        before, after, sure = form['LINK'].fullmatch(text[:match.start()].strip()), text[match.end():], match['every'] in ('từng', 'tung')
        if match['every'] != ('từng' if wording.accented else 'tung') and (form['SPAN'].match(after) or form['TURN'].match(after) and before['aspect'] and not before['link']):
            continue
        aspect = _aspect(form['DETAILED'].sub(' ', before['aspect']), wording)
        aspect = re.sub(r'^ai (?:là |la )?(?=\w)', 'người ' if wording.accented else 'nguoi ', aspect)  # "Ai ký từng loại giấy khen".
        firm = form['DETAILED'].search(text) if not form['NAMES'].search(text) else form['FIRM'].search(text)
        if aspect and not form['WHOLE'].fullmatch(aspect):
            asked = form['LASTS'].fullmatch(after) or form['ASKED'].fullmatch(after)
            if form['OTHER'].match(aspect):
                return None
            if (match['every'] or before['link']) and (topics := _topics(asked['topic'], wording)):
                return _Asked(topics, _points(aspect, wording), topics[0], wording.accented), wording
            continue
        if match['every'] and (often := form['OFTEN'].fullmatch(after)) and (topics := wording.topics(often['topic'])):
            return _Asked(topics, ('tần suất' if wording.accented else 'tan suat',), topics[0], wording.accented), wording
        if match['every'] and (acts := form['ACTS'].fullmatch(after)) and (topics := wording.topics(acts['topic'])):
            what = 'số ' + acts['count'] if acts['count'] else next(said for name, said in _ASKED_BY.items() if acts[name])
            return _Asked(topics, (what if wording.accented else _plain(what),), topics[0], wording.accented, True), wording
        if match['every'] and (refuses := form['REFUSES'].fullmatch(after)) and (topics := wording.topics(refuses['topic'])):
            return _Asked(topics, (refuses['aspect'],), topics[0], wording.accented, True), wording
        if (has := form['HAS'].fullmatch(after)) and (point := wording.trimmed(form['DETAILED'].sub(' ', has['aspect']))) and (topics := wording.topics(has['topic'])):
            if f'{topics[0]} '.startswith(f'{point} '):
                return None  # "Các đội an toàn gồm những đội nào": their names.
            return _Asked(topics, _points(point, wording), topics[0], wording.accented), wording
        if match['every'] and (number := form['NUMBER'].fullmatch(after)) and (topics := wording.topics(number['topic'])):
            return _Asked(topics, (f"{'số' if wording.accented else 'so'} {number['aspect']}",), topics[0], wording.accented), wording
        asked = form['ASKED'].fullmatch(after)
        if match['every'] and asked['told'] and (case := form['CASE'].fullmatch(asked['topic'])) and (topics := wording.topics(case['topic'])):
            return _Asked(topics, (case['aspect'],), topics[0], wording.accented, True, sure), wording
        if (firm or aspect or match['every'] and asked['told']) and (topics := _topics(form['DETAILED'].sub(' ', asked['topic']), wording)):
            return _Asked(topics, (), topics[0], wording.accented), wording
        if match['every'] and not aspect and (what := form['WHAT'].fullmatch(after)) and (topics := wording.topics(what['topic'])):
            return _Asked(topics, (what['aspect'],), topics[0], wording.accented, True, sure), wording
        if match['every'] and not aspect and (split := form['SPLIT'].fullmatch(after)):
            return (asked, wording) if (asked := _split(split['words'], form, wording)) else None
    return None


def _split(words, form, wording):
    """"Hạng gia hạn" is the "hạng" of a list of the document and the "gia hạn" of each."""
    words, foreign = words.split(), bool(other_documents(wording.hits))
    groups = _groups(tuple(wording.hits)) if len({hit.document_id for hit in wording.hits}) == 1 else ()
    for size in range(min(len(words), 5), 0, -1):
        topic = ' '.join(words[:size])
        if any(_headed(topic, group, wording.accented) if foreign else _worded(topic, group, wording.accented) is not None for group in groups):
            point = form['MUST'].sub('', ' '.join(words[size:]))
            return _Asked((topic,), (point,), topic, wording.accented, True) if point else None
    return None


def _topics(part, wording):
    """What the things are. "Từng dự án", "từng đề tài": here these words name no document."""
    whole = wording.trimmed(part, _AROUND)
    projects = 'dự án|đồ án|đề tài|báo cáo|văn bản'
    return wording.topics(part) or ((whole,) if whole in (projects if wording.accented else _plain(projects)).split('|') else ())


def _aspect(part, wording):
    whole = wording.trimmed(part, _AROUND)
    return whole if re.match(r'(?:số|so) ', whole) else wording.trimmed(part)  # "Số công nhân" is no "công nhân".


def _points(aspect, wording):
    parts = [_aspect(part, wording) for part in re.split(r' (?:và|cùng|với) ' if wording.accented else r' (?:va|cung|voi) ', aspect)]
    return tuple(dict.fromkeys(filter(None, (aspect, *parts) if len(parts) > 1 else parts)))


# ---- the lists of a document and what is said about each thing ----
_LABELLED = re.compile(r'^(?:[•▪●○◦*+–-]\s*|\(?\d{1,2}[.)]\s+|[a-zđ][.)]\s+)?(?P<label>[^\W\d_][^:.|;]{1,60}?)(?: \([^()]*\))?\s*:(?:\s+(?P<value>.*))?$')
_MARKED = re.compile(r'^(?:[•▪●○◦*+–-]|\(?\d{1,2}[.)]|[a-zđ][.)])\s')
_ORDER = re.compile(r'(?:stt|số thứ tự|tt|no\.?|#|id|mã|code)', re.I)


@dataclass(frozen=True)
class _Thing:
    name: str
    text: object  # Copied from the document, with the name in front when it stands there.
    cells: dict


@dataclass(frozen=True)
class _Group:
    rank: int        # 0: headings of their own, 1: a name and what follows it, from 2: the rows of a table, named by one of its columns.
    label: str       # The heading the list stands below.
    names: tuple     # What the list may be called.
    things: tuple


def _groups(hits):
    """Every list of one document whose things have something said about them."""
    found, below = [], {}
    for (_, path), rows in _outline(hits).items():
        if len(path) > 1:
            below.setdefault(path[:-1], []).append(_Thing(path[-1], _written(_Section(rows[0].title or '', path[-1], path[:-1], tuple(rows), len(path))), {}))
    for section, text in inner_sections(hits):
        if re.match(r'\d', section.label) and section.above:
            below.setdefault(section.above, []).append(_Thing(section.label, text, {}))
    for path, things in below.items():
        found.append(_Group(0, path[-1], (caption(path[-1]),), tuple(things)))
    for one in _lists(hits):
        if one.kind in ('row', 'heading') or one.text is None:
            continue
        label = one.above[-1] if one.above else one.hits[0].title or ''
        things = []
        for item in one.items:
            first = item.text.splitlines()[0].strip()
            named = one.kind == 'named' or '\n' in item.text and len(first.split()) <= 8
            labelled = None if named else _LABELLED.match('- ' + first)
            if named or labelled and len(item.text) > len(labelled['label']) + 9:
                things.append(_Thing(first.rstrip(': ') if named else labelled['label'], _sliced(one.text, item.start, item.end), {}))
        if len(things) >= .8 * len(one.items):
            found.append(_Group(0 if one.kind == 'named' else 1, label, tuple(title.rstrip(': ') for title in one.titles), tuple(things)))
    tables = {}
    for part in sorted(_parts(hits), key=lambda part: len(part.text.value)):  # The smallest part owns its table.
        for table in _tables(part):
            head = table[0][2]
            if len(table) > 2 and all(re.fullmatch(r'Cột [A-Z]+', name) for name in head) and len(set(head.values())) == len(head) and all(value and len(value) < 40 and not re.search(r'\d', value) for value in head.values()):
                table = [(start, line, {head[name]: value for name, value in cells.items()}) for start, line, cells in table[1:]]  # The first row names the columns.
            tables.setdefault(table[0][1], (part, [row for row in table if not _TOTAL.fullmatch(next(iter(row[2].values()), ''))]))
    for part, rows in tables.values():
        columns = [name for name in (rows[0][2] if rows else ()) if not _ORDER.fullmatch(name)]
        for rank, column in enumerate(columns, 2) if len(columns) > 1 else ():
            # A table of tools may open with what each is for: any column that tells the rows apart can name them.
            values = {cells.get(column, '') for _, _, cells in rows}
            if rank == 2 or len(values) == len(rows) and all(len(value) > 1 and re.search(r'[^\W\d_]', value) for value in values):
                found.append(_Group(rank, part.section.label, (column, caption(part.section.label)), tuple(
                    _Thing(cells.get(column, ''), _sliced(part.text, start, start + len(line)), cells) for start, line, cells in rows)))
    return [group for group in found if len(group.things) > 1 and not _CHANGES.match(caption(group.label)) and sum(_says_more(thing) for thing in group.things) >= .6 * len(group.things)]


def _elsewhere(hits, groups):
    """The headings that name no list of the document: a "bước khôi phục" of the "Restore Steps" is no "Backup Type"."""
    labels = {caption(name) for group in groups for name in (*group.names, group.label)}
    # The whole document only names its parts: these are headings like any other.
    things = {caption(thing.name) for group in groups if not any(caption(thing.name) in labels for thing in group.things) for thing in group.things}
    return list(dict.fromkeys(name for _, path in _outline(hits) if path and (name := caption(path[-1])) not in labels | things))


def _says_more(thing):
    return bool(thing.cells) or len(re.findall(r'\w+', thing.text.value)) > len(re.findall(r'\w+', thing.name)) + 2


def _spelled(text, accented):
    text = unicodedata.normalize('NFC', text).casefold()
    return re.findall(r'[^\W_]+', text if accented else fold(text))


def _worded(topic, group, accented):
    """How many words the name of a list has besides the topic; None when the topic is not what it is called."""
    said, best = _spelled(topic, accented), []
    several = {'các', 'những', 'cac', 'nhung'}
    for title in group.names:
        words = _spelled(re.sub(r'^(?:(?:phần|chương|mục|part|section) )?[A-Z][.)] ', '', caption(title), flags=re.I), accented)  # "Phần A. Nhóm người dùng"
        for at in range(len(words) - len(said) + 1):
            # "Quy định về các hạng hội viên" are the "hạng hội viên", a "Thủ tục chuyển hạng hội viên" is something else.
            if words[at:at + len(said)] == said and (not at or words[at - 1] in several):
                best.append(len(words) - len(said) - (at > 0 and words[0] in several))
    things = [_spelled(caption(thing.name), accented) for thing in group.things]
    shared = [words[0] for words in takewhile(lambda words: len(set(words)) == 1, zip(*things))]
    if sum(words[:len(said)] == said for words in things) >= max(2, .6 * len(things)) or said and set(said) <= set(shared):
        best.append(1)  # "Từng hạng": Hạng Đồng, Hạng Bạc, Hạng Vàng; "từng cấp sự cố": Sự cố cấp 1, Sự cố cấp 2.
    return min(best, default=None)


def _head(name):
    """The last word of an English name, "Terms of loan" → term; '' for a name in one of its other forms."""
    words = re.findall(r'[a-z]+', re.split(r'[(:]| (?:of|for|in|per|by|to|at|on|and|or) ', name.casefold())[0])
    return ('' if not words else 'duty' if words[-1] == 'duties' else 'activity' if words[-1] == 'activities' else 'category' if words[-1] == 'categories' else words[-1] if words[-1] in _HEADS else
            next((word for ending in ('s', 'es') if (word := words[-1].removesuffix(ending)) in _HEADS), ''))


def _means(phrase, name, accented):
    return any(_spelled(phrase, accented) == _spelled(meaning, accented) for meaning in _HEADS.get(_head(name), ()))


def _headed(topic, group, accented):
    """"Từng giai đoạn" are the "Recovery Phases": a heading in the plural or the column that names the rows."""
    return any(_means(topic, name, accented) and (re.search(r's(?:$|[ (:])', name.casefold()) or group.rank > 1 and name == group.names[0]) for name in group.names)


def _twins(one, other):
    """"Vaccines Offered" and the table of their "Costs" name the same things: "Influenza vaccine", "Influenza"."""
    first, second = ([words for thing in group.things if (words := set(_spelled(caption(thing.name), False)))] for group in (one, other))
    return sum(any(name <= known or known <= name for known in second) for name in first) >= .6 * max(len(group.things) for group in (one, other))


def _all_told(called, groups):
    """The lists called, after those that name the same things and say more: a price list knows the "vaccines", their headings what they are for."""
    best = called[:1]
    return sorted((group for group in groups if group in best or any(group.rank < one.rank and _twins(one, group) for one in best)), key=lambda group: group.rank) + called[1:]


def _surest(scores, lists, least, ahead):
    """The lists far enough ahead of all that name other things; none when it is not clear which one is meant."""
    scores = sorted(scores, reverse=True)
    if not scores or scores[0][0] < least:
        return []
    best = lists[scores[0][1]]
    return [lists[index] for score, index in scores if score > scores[0][0] - ahead] if all(
        _twins(best, lists[index]) for score, index in scores if score > scores[0][0] - ahead) else []


async def _called(grounded, command, asked, groups, foreign, accented, hits):
    """The lists the question may mean, the most likely one first."""
    # "School card: Loan limit, Late fee" are the points of one card, as the "Adult card" beside it has them: "từng loại thẻ" means the cards.
    lists = [group for group in groups if group.rank != 1 or not any(
        any(thing.name == group.label for thing in other.things) and any(
            thing.name != group.label and 2 * sum(point.name in thing.text.value for point in group.things) >= len(group.things) for thing in other.things)
        for other in groups if other is not group and not other.things[0].cells)]
    found = await _called_among(grounded, command, asked, lists, foreign, accented, hits) if lists else []
    return found or (await _called_among(grounded, command, asked, groups, foreign, accented, hits) if not foreign and len(lists) < len(groups) else [])


async def _called_among(grounded, command, asked, groups, foreign, accented, hits):
    if not foreign:
        for topic in asked.topics:
            for said in dict.fromkeys((topic, re.sub(r'^(?:loại|kiểu|dạng|nhóm|loai|kieu|dang|nhom) (?=\w)', '', topic))):
                fits = sorted(((extra, group.rank, index) for index, group in enumerate(groups) if (extra := _worded(said, group, accented)) is not None))
                if fits:
                    return [groups[index] for _, _, index in fits]
        # The "mức chậm trả" are the rows of the column "Mức chậm" below "Xử lý chậm trả".
        said = _spelled(asked.topics[0], accented)
        return [group for group in groups if group.rank > 1 and 1 < len(named := _spelled(group.names[0], accented)) < len(said) and said[:len(named)] == named
                and set(said[len(named):]) <= set(_spelled(group.label, accented))]
    names = list(dict.fromkeys(name for group in groups for name in group.names))
    # "Các kiểm thử" are the "Testing Types", not the rows of a column "Test".
    meant = [*await _meant(grounded, command, [f'loại {topic}' for topic in asked.topics], names, known=True),
             *await _meant(grounded, command, asked.topics, names, title=hits[0].title or '', complete=True, spare=1)]
    if not meant:
        # "Từng vai trò" of the "Volunteer Roles", "từng đội" of the "Safety Teams": the last word says what the things are.
        terms, said = _meanings()[1], {_bag(topic) for topic in asked.topics}
        ends = [name for name in names if (words := re.findall(r'[a-z]+', name.casefold())) and len(words) < 5 and any(_bag(meaning) in said for meaning in terms.get(words[-1].removesuffix('s'), ()))]
        meant = ends if len(set(ends)) == 1 else []
    if not meant:
        headed = [group for group in groups if _headed(asked.topics[0], group, accented)]
        if headed and len({group.label for group in headed}) == 1:
            return sorted(headed, key=lambda group: group.rank)
    if not meant:
        # "Loại lô đất" is not near "Plots", but near "Plots: Raised bed, Ground plot, Greenhouse table".
        listed = [group for group in groups if group.rank < 3]
        # The whole document only names its parts.
        listed = [group for group in listed if group.rank or not any(thing.name == other.label for other in listed if other is not group for thing in group.things)]
        listed = list({group.things[0].text.value: group for group in reversed(listed)}.values())
        titles = [(caption(name), index) for index, group in enumerate(listed) for name in group.names]
        titles += [(name, -1) for name in _elsewhere(hits, groups)[:_MAX_ROWS]]
        vectors = await _compared(grounded, command, [asked.topics[0], *(name for name, _ in titles),
            *(f"{caption(group.names[-1])}: {', '.join(caption(thing.name) for thing in group.things[:8])}" for group in listed)]) if listed else None
        if vectors:
            said, named, filled = vectors[0], vectors[1:len(titles) + 1], vectors[len(titles) + 1:]
            english = await in_english(grounded, command, asked.topics[0])
            told = (await _compared(grounded, command, [english]) if english else None) or [said]
            least = _BOTH_SURE if english else _SURE
            by_name, column = {}, set()
            for (name, index), vector in zip(titles, named):
                if (score := (cosine(said, vector) + cosine(told[0], vector)) / 2) > by_name.get(index, 0):
                    by_name[index] = score
                    (column.add if listed[index].rank == 2 and name == caption(listed[index].names[0]) else column.discard)(index)
            other = by_name.pop(-1, 0)
            # "Chức vụ" is a "position": the "Officer Positions", when nothing else ends with that word.
            wanted = _stems(re.sub(r'\b(?:types?|kinds?|sorts?|lists?) of\b', '', english))
            ends = {index for (name, index), vector in zip(titles, named) if wanted and (words := _stems(name)) and words[-1] == wanted[-1] and set(wanted) <= set(words) and cosine(said, vector) >= _ABOUT}
            full = {index: cosine(said, vector) for index, vector in enumerate(filled)}
            sure = [listed[index] for index in ends if index >= 0] if len(ends) == 1 else _surest(
                [(score, index) for index, score in by_name.items()], listed, least, _AHEAD) or _surest([(score, index) for index, score in full.items()], listed, _ABOUT, _APART)
            if len(ends) != 1 and other >= _NAMED and any(one is sure[0] and other > max(by_name.get(index, 0), full[index]) for index, one in enumerate(listed) if sure):
                sure = []  # Another heading is nearer.
            if len(asked.topics[0].split()) == 1 and asked.points and len(ends) != 1:
                # A "gói" may be any list of the document: the one that has the point is meant.
                sure = sure[:1] + [listed[index] for score, index in sorted(((score, index) for index, score in by_name.items()), reverse=True) if score > _ABOUT and listed[index] not in sure[:1]]
            # The title of a table does not say which column names its rows, the title of a column does.
            whole = [one.label for one in sure if one.rank == 2 and not any(listed[index] is one for index in column)]
            return sorted((group for group in groups if any(group is one for one in sure) or group.rank > 2 and group.label in whole), key=lambda group: group.rank)
    order = {name: index for index, name in reversed(list(enumerate(meant)))}
    fits = sorted((group.rank, min(order[name] for name in group.names if name in order), index) for index, group in enumerate(groups) if any(name in order for name in group.names))
    return [groups[index] for *_, index in fits]


def _stems(phrase):
    """The words of an English name without their plural, "Backup Types" → backup, type."""
    return [re.sub(r'(?<=[a-z]{3})(?<!s)s$', '', re.sub(r'ies$', 'y', word)) for word in re.findall(r'[a-z]+', phrase.casefold()) if word not in ('the', 'a', 'an', 'of', 'and', 'for')]


# ---- one point about each thing ----
def _values(thing):
    """{label: (what is said, start, end)} of the labelled lines below the name of a thing, or of the cells of its row."""
    if thing.cells:
        return {column: (value, 0, len(thing.text.value)) for column, value in thing.cells.items() if value and value != thing.name}
    lines, position = [], 0
    for line in thing.text.value.splitlines(keepends=True):
        if line.strip():
            lines.append((position + line.find(line.strip()), line.strip()))
        position += len(line)
    found, current = {}, None
    for start, line in lines:
        match = _LABELLED.match(line) if ' | ' not in line else None
        if match and match['label'].casefold() != thing.name.casefold():
            current = match['label']
            found.setdefault(current, (match['value'] or '', start, start + len(line)))
        elif current and (_MARKED.match(line) and not found[current][0] or not _MARKED.match(line) and line[0].islower() or found[current][0].startswith('\n') and _MARKED.match(line)):
            said, begin, _ = found[current]  # The points below "Quyền lợi:".
            found[current] = f'{said}\n  {line}', begin, start + len(line)
        else:
            current = None
    return {label: row for label, row in found.items() if row[0].strip()}


def _brief(value):
    """The first words of a value: "one dose every autumn"."""
    return ' '.join(re.split(r'[,;.:](?:\s|$)', _quoted(value.strip()))[0].split()[:9])


def _counted(point, values):
    """What is asked for as a number has figures: the "số hội viên" of a branch is not its "Manager"."""
    return not re.match(r'(?:số|so) ', point) and not any(form.fullmatch(point) for form in _FORMS['MONEY'].values()) or 2 * sum(
        bool(re.search(r'\d|\b(?:one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|none|no|free|unlimited|không|miễn phí)\b', value, re.I)) for value in values) >= len(values)


def _people(values):
    """The values are names of people: "Lucia Ferreira", "Dr. Hana Suzuki"."""
    def name(value):
        words = re.sub(r'^(?:mr|ms|mrs|dr|prof)\.? ', '', value.strip(), flags=re.I).split()
        return 2 <= len(words) <= 5 and all(re.fullmatch(r"[^\W\d_][\w'’.-]*", word) and word[0].isupper() for word in words)
    return len(values) > 0 and sum(map(name, values)) >= .8 * len(values)


async def _label(grounded, command, point, labels, values, foreign, accented):
    """The label or the column that gives this point; '' unless there is one for certain."""
    alike = next((group for group in _ALIKE if point in (group if accented else map(_plain, group))), ())
    # "Lưu ý khi làm" is the "Lưu ý".
    bare = re.sub(_POINT_ENDS if accented else _plain(_POINT_ENDS), '', point)
    alike = alike or next((group for group in _ALIKE if bare in (group if accented else map(_plain, group))), ())
    wordings = tuple(dict.fromkeys((point, bare, *alike, re.sub(r'^(?:số|so) (?=\w)', '', point))))
    if not foreign:
        for said in (_spelled(wording, accented) for wording in wordings):
            words = {label: _spelled(label, accented) for label in labels}
            held = [label for label in labels if words[label] == said] or [
                label for label in labels if any(words[label][at:at + len(said)] == said for at in range(len(words[label]) - len(said) + 1))]
            if held:
                return held[0] if len(held) == 1 else ''
        return ''
    whole, terms = _meanings()
    bags = {label: _bags(label, whole, terms) for label in labels}
    for wording in wordings:
        said = _bag(wording)
        # "Annual fee" is the "phí"; one syllable alone is no part of a meaning: "giá" and "gia hạn" are the same without accents.
        held = [label for label in labels if _same(wording, label, whole, terms)] or [label for label in labels if _means(wording, label, accented)] or [
            label for label in labels if len(said) > 1 and any(said <= bag for bag in bags[label])]
        if held:
            return held[0] if len(held) == 1 else ''
    # "Ai đảm nhận từng vai trò": the column with the names of people.
    if re.match(r'(?:người|nguoi) ', point) and (people := [label for label in labels if _people([found[label][0] for found in values if label in found])]):
        if len(people) == 1:
            return people[0]
        labels = people
    # "Schedule" may be anything, "Schedule: three doses at 0, 1 and 6 months" is a "lịch tiêm". The first words are enough, more of them hide the label.
    shown = [f'{label}: {_brief(value)}' for label in labels for value in [found[label][0] for found in values if label in found][:2]]
    wordings = wordings[:5]
    if not shown:
        return ''
    vectors = await _compared(grounded, command, [*wordings, *labels, *shown])
    if vectors is None:
        return ''
    names = dict(zip(labels, vectors[len(wordings):]))
    filled = {label: [vector for text, vector in zip(shown, vectors[len(wordings) + len(labels):]) if text.startswith(f'{label}: ')] for label in labels}

    def fitting(label):
        return label if _counted(point, [found[label][0] for found in values if label in found]) else ''

    def like(vector, label):
        return (cosine(vector, names[label]) + sum(cosine(vector, one) for one in filled[label]) / max(1, len(filled[label]))) / 2
    best, ahead, label, wording = 0, 0, '', ''
    for said, vector in zip(wordings, vectors):
        alone = sorted(((cosine(vector, names[one]), one) for one in labels), reverse=True)
        if alone[0][0] >= _LABEL_ALONE and (len(alone) < 2 or alone[0][0] - alone[1][0] >= _LABEL_AHEAD) and not known_elsewhere(point, bags[alone[0][1]], whole, terms):
            return fitting(alone[0][1])
        scores = sorted(((like(vector, one), one) for one in labels), reverse=True)
        if scores[0][0] > best:
            best, ahead, label, wording = scores[0][0], scores[0][0] - (scores[1][0] if len(scores) > 1 else 0), scores[0][1], said
    if known_elsewhere(point, bags[label], whole, terms):
        return ''
    if best >= _LABEL_SURE and ahead >= _LABEL_AHEAD:
        return fitting(label)
    english = await in_english(grounded, command, point)
    told = await _compared(grounded, command, [english]) if english else None
    if not told:
        return ''
    scores = sorted((((like(vector, label) + like(told[0], label)) / 2, label) for label in labels for vector in [vectors[wordings.index(wording)]]), reverse=True)
    ahead = scores[0][0] - (scores[1][0] if len(scores) > 1 else 0)
    label = scores[0][1]
    return fitting(label) if scores[0][0] >= _LABEL_BOTH and ahead >= _BOTH_AHEAD and not known_elsewhere(point, bags[label], whole, terms) else ''


async def _pointed(grounded, command, asked, group, foreign, accented):
    """(hit, text, quotes, the label when there is one) with the points asked about for every thing of the list."""
    values = [_values(thing) for thing in group.things]
    count = {}
    for label in (label for found in values for label in found):
        count[label] = count.get(label, 0) + 1
    labels = [label for label, times in count.items() if times >= max(2, .5 * len(values))]
    if not labels:
        return None if foreign else _sentences_about(asked, group, accented)
    first, *parts = asked.points
    # "Mục tiêu và tiêu chí" is one label only when a label says both.
    whole = await _label(grounded, command, first, labels, [] if parts else values, foreign, accented)
    chosen = [whole] if whole else [await _label(grounded, command, part, labels, values, foreign, accented) for part in parts]
    if not chosen or not all(chosen):
        return None
    lines, quotes, without = [], [], []
    for thing, found in zip(group.things, values):
        told = [(label, *found[label]) for label in dict.fromkeys(chosen) if label in found]
        if not told:
            without.append(_quoted(caption(thing.name)))
            continue
        if thing.cells and foreign:  # A row, which is translated cell by cell.
            column = next(name for name, value in thing.cells.items() if value == thing.name)
            lines.append('- ' + ' | '.join(f'{label}: {_quoted(value)}' for label, value in ((column, thing.name), *((label, value) for label, value, _, _ in told))))
        elif len(chosen) == 1:
            lines.append(f'- {_quoted(caption(thing.name))}: {told[0][1].strip() if chr(10) not in told[0][1] else told[0][1]}')
        else:
            lines += [_quoted(caption(thing.name)), *(f'• {label}: {value}' for label, value, _, _ in told)]
        quotes += [quote for _, _, start, end in told for quote in _quotes(thing.text, start, end)]
    if not quotes or len(lines) > _MAX_ROWS * len(chosen) or sum(map(len, lines)) > (_FOREIGN_ROOM if foreign else _ROOM) + 400:
        return None
    what = ' và '.join(asked.points[1:] or asked.points) if foreign else ' và '.join(label[:1].lower() + label[1:] for label in dict.fromkeys(chosen))
    what = f'phần “{what}”' if re.match(r'không |chưa ', what) or asked.read and foreign and asked.points[0] not in _ASKED_BY.values() and not what.startswith('số ') else what
    text = f'Theo “{_quoted(group.label)}”, {what} của từng {_said(asked)} như sau:\n' + '\n'.join(lines)
    if without:
        text += f'\n(Không thấy tài liệu ghi ý này cho: {"; ".join(without)}.)'
    return quotes[0].hit, text, quotes[:_MAX_QUOTES], chosen[0] if len(chosen) == 1 else ''


def _sentences_about(asked, group, accented):
    """"Trưởng khu của từng khu" in the text of each: the one or two sentences of every thing that speak of a "trưởng khu"."""
    alike = next((words for words in _ALIKE if asked.points[0] in (words if accented else map(_plain, words))), ())
    wordings = [_spelled(wording, accented) for wording in (asked.points[0], *alike)]
    lines, quotes = [], []
    for thing in group.things:
        found = []
        for sentence in re.finditer(r'[^\n]+?(?:[.!?;](?=\s|$)|(?=\n)|$)', thing.text.value):
            words = _spelled(sentence[0], accented)
            if any(words[at:at + len(said)] == said for said in wordings for at in range(len(words) - len(said) + 1)) and sentence[0].strip() != thing.name:
                found.append(sentence)
        if not 0 < len(found) < 3:
            return None
        told = ' '.join(one[0].strip() for one in found)
        lines.append('- ' + (told if told.startswith(thing.name) else f'{_quoted(caption(thing.name))}: {told}'))
        quotes += [quote for one in found for quote in _quotes(thing.text, one.start(), one.end())]
    return quotes[0].hit, f'Theo “{_quoted(group.label)}”, {asked.points[0]} của từng {_said(asked)} như sau:\n' + '\n'.join(lines), quotes[:_MAX_QUOTES], ''


# ---- everything about each thing ----
def _said(asked):
    """What the things are called in an answer; a word typed without accents or in English is not repeated."""
    return asked.said if asked.accented and (not asked.said.isascii() or all(vietnamese_word(word) for word in asked.said.split())) else 'mục'


def _told(asked, group, foreign):
    """(hit, text, quotes) with the text of every thing; the beginning of each when all of it is too long."""
    things = [thing for thing in group.things if thing.text.spans]
    room = _FOREIGN_ROOM if foreign else _ROOM
    if len(things) < len(group.things) or room // len(things) < _LEAST_ROOM and sum(len(thing.text.value) for thing in things) > room:
        return None
    ends, left = {}, len(things)
    for index, thing in sorted(enumerate(things), key=lambda row: len(row[1].text.value)):  # What short ones leave goes to the long ones.
        ends[index] = _cut(thing.text.value, 0, len(thing.text.value), room // left)
        room, left = room - ends[index], left - 1
    lines, quotes, short = [], [], None
    for index, thing in enumerate(things):
        shown = '- ' + ' | '.join(f'{name}: {value}' for name, value in thing.cells.items()) if thing.cells else _display(thing.text.value[:ends[index]])
        named = bool(thing.cells) or thing.name in shown.lstrip()[:len(thing.name) + 7]  # "1) Hall of Ropes: …".
        lines += [_quoted(thing.name)] * (not named) + [shown]
        quotes += _quotes(thing.text, 0, ends[index])
        short = short or (thing.name if ends[index] < len(thing.text.value) else None)
    lead = f'Bảng ở “{_quoted(group.label)}” có {len(things)} dòng' if things[0].cells else f'Tài liệu nêu {len(things)} {_said(asked)} ở “{_quoted(group.label)}”'
    text = f'{lead}:\n' + '\n'.join(lines)
    if short:
        text += f'\n(Phần dài chỉ ghi đoạn đầu. Bạn hỏi “Chi tiết về {_quoted(caption(short))}” để xem đủ.)'
    return (quotes[0].hit, text, quotes[:_MAX_QUOTES], '') if quotes else None


async def counted_things(grounded, command, question, hits):
    """"Có mấy loại vắc xin" when no title says so: how many things the list of them has, by name."""
    parsed = asked_for(question, hits, states=False)
    if not parsed or parsed[0].kind != 'COUNT' or parsed[0].place:
        return None
    (asked, hits), wording = parsed, Wording(question, hits)
    if not hits or len({hit.document_id for hit in hits}) != 1:
        return None
    foreign, groups = bool(other_documents(hits)), _groups(tuple(hits))
    called = await _called(grounded, command, _Asked(asked.topics, (), asked.topics[0], wording.accented), groups, foreign, wording.accented, tuple(hits)) if groups else []
    for group in called:
        # The parts of a chapter "Hội viên" are its rights and duties, and no members.
        kind = re.match(r'(?:loại|kiểu|dạng|hình thức|hạng|nhóm|cấp|bậc|mức|giai đoạn|bước|gói|khu|tuyến|chức vụ|chức danh|vị trí|vai trò|loai|kieu|dang|hinh thuc|hang|nhom|cap|bac|muc|giai doan|buoc|goi|khu|tuyen|chuc vu|chuc danh|vi tri|vai tro)\b', asked.topics[0])
        first = _spelled(asked.topics[0], wording.accented)[:1]
        if kind or not foreign and sum(_spelled(caption(thing.name), wording.accented)[:1] == first for thing in group.things) >= .6 * len(group.things):
            quotes = [quote for thing in group.things for quote in _quotes(thing.text, 0, min(len(thing.text.value), 200))][:_MAX_QUOTES]
            lead = f'tài liệu nêu {len(group.things)} {asked.topics[0] if wording.accented else "mục"} ở “{_quoted(group.label)}”'
            text = _several(lead, asked, len(group.things)) + ':\n' + '\n'.join(f'- {_quoted(caption(thing.name))}' for thing in group.things)
            return [(quotes[0].hit, text, quotes)] if quotes else None
    return None


def only_names(question, hits, text):
    """The text only names the things a question asks a point about: "công dụng của từng loại máy" answered with the machines."""
    parsed = asked_each(question, hits)
    if not parsed or not parsed[0].points:
        return False
    names = {_quoted(caption(thing.name)).casefold() for group in _groups(tuple(parsed[1].hits)) for thing in group.things}
    lines = [re.sub(r'^\s*(?:[-•*]|\d+[.)])\s+', '', line).strip().casefold() for line in text.splitlines()[1:] if line.strip()]
    return len(lines) > 1 and all(line in names or caption(line) in names for line in lines)


def _without_points(groups):
    """The lists of things: "Công việc, Lương, Yêu cầu" below each post are what is said about it."""
    names = [{caption(thing.name) for thing in group.things} for group in groups]
    return [group for group, own in zip(groups, names) if group.things[0].cells or not any(
        other is not own and rival.label != group.label and 2 * len(own & other) >= len(own) for rival, other in zip(groups, names))]


def _partly_told(question, hits, answer):
    """The list an answer to "từng …" took only some of its things from: whatever the question calls them, the reader found one."""
    wording = Wording(question, hits)
    form = {name: patterns[wording.accented] for name, patterns in _FORMS.items()}
    text = form['DETAILED'].sub(' ', wording.bare())
    if not form['ONE'].search(text) or form['CHOSEN'].search(text) or len({hit.document_id for hit in wording.hits}) != 1:
        return None

    def spoken(name, text, firmly=False):
        words = _spelled(caption(name), True)
        at = re.search(r'(?<!\w)' + r'[\W_]+'.join(map(re.escape, words)) + r'(?!\w)', unicodedata.normalize('NFC', text), re.I) if words else None
        return bool(at) and (not firmly or len(words) > 1 or at[0][0].isupper())  # "thuốc" in a sentence is no "Thuốc" of the list.
    groups = _without_points([group for group in _groups(tuple(wording.hits)) if group.rank < 3])
    # The parts of the whole document are no list.
    groups = [group for group in groups if not any(thing.name == other.label for other in groups if other is not group for thing in group.things)]
    found, said = [], set(_spelled(answer, False))
    for group in groups:
        if any(spoken(thing.name, question) for thing in group.things):
            continue
        texts = [set(_spelled(thing.text.value, False)) for thing in group.things]
        told = [spoken(thing.name, answer) or bool(said & text - set().union(*(other for other in texts if other is not text))) for thing, text in zip(group.things, texts)]
        if any(spoken(thing.name, answer, True) for thing in group.things):
            if all(told):
                return None
            found.append(group)
    foreign = bool(other_documents(hits))
    if not found or any(not _twins(found[0], group) for group in found[1:]):
        return None
    return next((shown for group in sorted(found, key=lambda group: group.rank) if (shown := _told(_Asked(('mục',), (), 'mục'), group, foreign))), None)


async def left_out(grounded, command, question, hits, answer):
    """[(hit, text, quotes, '')] with the text of every thing when an answer about each of them leaves some out; else None.

    answer: what the reader wrote, '' when it wrote nothing usable. A refusal never comes here.
    """
    parsed = asked_each(question, hits)
    if not parsed or not parsed[0].points or len(parsed[0].points[-1].split()) > _MAX_POINT:
        partly = _partly_told(question, hits, answer) if answer else None
        return partly and [(partly[0], f'Đây là toàn bộ nội dung tài liệu ghi.\n{partly[1]}', *partly[2:])]
    (asked, wording), others = parsed, other_documents(hits)
    if len({hit.document_id for hit in wording.hits}) != 1:
        return None
    foreign, groups = wording.hits[0].external_document_id in others, _groups(tuple(wording.hits))
    called = await _called(grounded, command, asked, groups, foreign, wording.accented, tuple(wording.hits)) if groups else []
    if not called and answer and (partly := _partly_told(question, hits, answer)):
        return [(partly[0], f'Đây là toàn bộ nội dung tài liệu ghi.\n{partly[1]}', *partly[2:])]
    said = set(_spelled(answer, False))
    if foreign and len(asked.topics[0].split()) == 1 and len({group.label for group in called}) > 1:
        # Which list a "gói" is one of, only the things in the answer say.
        called = [group for group in called if any(set(_spelled(caption(thing.name), False)) <= said for thing in group.things)]
        if len({group.label for group in called}) > 1:
            return None
    for group in _all_told(called, groups):
        # A thing is spoken of by its name or by what only stands in its text: "vé cuối tuần là GBP 110" is the "Weekend Pass".
        texts, wanted = [set(_spelled(thing.text.value, False)) for thing in group.things], set(_spelled(asked.points[0], False))
        told = [set(_spelled(caption(thing.name), False)) <= said or bool(said & text - set().union(*(other for other in texts if other is not text)))
                for thing, text in zip(group.things, texts)]
        if asked.read and not any(told) and not (foreign and asked.every):
            return None  # "Mỗi hội viên đóng bao nhiêu phí" may be answered without any list.
        # "Độ sâu của từng hồ": the shower beside the two pools has none.
        # "Số lượng tối đa của từng gói": a "mức đóng góp" is none, and every line of the package is there to be seen.
        labelled = sum(bool(_values(thing)) for thing in group.things) >= .5 * len(group.things)
        alike = next((words for words in _ALIKE if asked.points[0] in (words if wording.accented else map(_plain, words))), ())
        unheard = not foreign and labelled and not asked.read and not any(f' {" ".join(_spelled(one, False))} ' in f' {" ".join(_spelled(thing.text.value, False))} ' for one in (*asked.points, *alike) for thing in group.things)
        # "Phí của từng nhóm" is an amount, or that there is none.
        unheard = unheard or bool(_FORMS['MONEY'][wording.accented].fullmatch(asked.points[0]) and answer and not _FORMS['PAID'][True].search(answer.casefold()))
        if answer and not unheard and all(one or not foreign and any(wanted & other for other in texts) and not wanted & text for one, text in zip(told, texts)):
            return None
        if answer and not unheard and 2 * sum(told) >= len(told) and len(re.findall(r'^\s*(?:[-•*]|\d+[.)])\s', answer, re.M)) >= len(told):
            return None
        if found := _told(asked, group, foreign):
            point = asked.points[0] if wording.accented else 'ý này'
            lead = 'Đây là toàn bộ nội dung tài liệu ghi.' if asked.read else f'Tài liệu không có mục nào tên “{_quoted(point)}”, nên đây là toàn bộ nội dung.'
            return [(found[0], f'{lead}\n{found[1]}', *found[2:])]
    return None


async def each_answer(grounded, command, question, hits):
    """[(hit, text, quotes, what its lines are about)] for each document that has the list, or None when the question is about something else."""
    parsed = asked_each(question, hits)
    if not parsed:
        return None
    asked, wording = parsed
    others, documents, result = other_documents(wording.hits), {}, []
    for hit in wording.hits:
        documents.setdefault(hit.document_id, []).append(hit)
    whole, terms = _meanings()
    for own in documents.values():
        foreign, certain = own[0].external_document_id in others, True
        groups = _groups(tuple(own))
        called = await _called(grounded, command, asked, groups, foreign, wording.accented, tuple(own)) if groups else []
        for group in _all_told(called, groups):
            if not asked.points:
                found = _told(asked, group, foreign)
            else:
                found = await _pointed(grounded, command, asked, group, foreign, wording.accented)
                if not found and group.rank == 1 and _FORMS['DOING'][wording.accented].fullmatch(asked.points[0]):
                    found = _told(asked, group, foreign)  # "First aid team: treats injuries" says what they do.
            if found:
                certain = not foreign or any(_same(topic, name, whole, terms) or _headed(topic, group, wording.accented) for topic in asked.topics for name in group.names)
                result.append((certain, found))
                break
    # "Từng chuyến đi" of one document are not the "Project Phases" of another, which only seemed to be the nearest there.
    result = [found for certain, found in result if certain or not any(sure for sure, _ in result)]
    return result if 0 < len(result) <= 4 else None


# ---- a question that goes on with the list of the one before ----
_OPENS = re.compile(r'^\s*(?:(?:thế|the|vậy|vay|còn|con|rồi|roi|à|ừ|ok|oke)\s+)+(?=\w)', re.I)
_CLOSES = re.compile(r'(?:\s+(?:thì sao|thi sao|thì thế nào|thi the nao|nữa|nua|nhỉ|nhi|ạ|đi|di|nhé|nhe|vậy|vay))+\s*[?.!]*\s*$', re.I)
_ANY_THING = frozenset('cai loai muc y phan thu dang kieu'.split())  # "Chi tiết từng cái đi".
_MORE_OF_IT = re.compile(r'(?:(?:noi|giai thich|trinh bay|neu|ke|mo ta|viet|cho biet) )?(?:ro|chi tiet|cu the|ky|ki)(?: (?:hon|them|ra|ve|cac|nhung|tat ca|cai|loai|muc|y|do|nay|tren))*')
_EACH_ONE = re.compile(r'(?<!\w)(từng|mỗi|tung|moi) (?:cái|cai|thứ|thu)(?: (?:một|mot|đó|do|này|nay|trên|tren))?(?= (?:là|la|có|co|bao|mấy|may|cần|can|phải|phai|được|duoc|thì|thi|như|nhu|thế|the|ra|kéo|keo|hết|het|ở|o)(?!\w)|$)', re.I)
_ASKS = {True: re.compile(r'(?<!\w)(?:gì|nào|ai|đâu|bao (?:nhiêu|lâu|giờ)|mấy|sao|không|chưa|từng|mỗi)(?!\w)', re.I)}
_ASKS[False] = re.compile(_plain(_ASKS[True].pattern), re.I)


def each_followup(hits, question, earlier):
    """The whole question for "chi tiết từng cái đi" after "có mấy loại vé", for "còn giá thì sao" after "quyền lợi của từng loại vé".

    `earlier`: the questions before, latest first. Each may itself have leaned on the one before it.
    """
    whole, skipped = '', False
    for asked in reversed(earlier[:4]):
        # A turn that goes on in a way not understood here leaves the list of the one before it in place.
        going_on = _CLOSES.sub('', _OPENS.sub('', asked)).strip(' ?.!') != asked.strip(' ?.!') and not asked_each(asked, hits)
        said = _each_continued(hits, asked, whole)
        skipped = not said and bool(whole) and going_on
        whole = said or (whole if skipped else asked)
    # "Chi tiết hơn" is about the turn just before, whatever that was.
    return None if skipped and _MORE_OF_IT.fullmatch(fold(_CLOSES.sub('', _OPENS.sub('', question)).strip(' ?.!'))) else _each_continued(hits, question, whole)


def _each_continued(hits, question, past):
    parsed = asked_each(past, hits) if past else None
    counted = asked_for(past, hits, states=False) if past and not parsed else None
    things = parsed[0].topics[0] if parsed else counted[0].topics[0] if counted and counted[0].kind in ('COUNT', 'LIST') and not counted[0].place else ''
    if not things:
        return None
    left = _CLOSES.sub('', _OPENS.sub('', question)).strip(' ?.!')

    def written(text):
        # Typed without accents, now or before: the lists are compared without them as well.
        return fold(text) if left.isascii() or past.isascii() else text
    if _EACH_ONE.search(left):
        return written(_EACH_ONE.sub(lambda match: f'{match[1]} {things}', left, count=1))
    if asked := asked_each(left, hits):
        topic = re.sub(r' (?:một|mot|đó|do|này|nay|trên|tren)$', '', asked[0].topics[0])
        if fold(topic) not in _ANY_THING and not fold(things).startswith(fold(topic) + ' '):
            return None
        each = r'\s+'.join(map(re.escape, topic.split()))
        said = re.sub(rf'(?<!\w)((?:từng|mỗi|tung|moi|các|những|cac|nhung)\s+){each}(?!\w)(?:\s+(?:một|mot|đó|do|này|nay|trên|tren)(?!\w))*', lambda match: match[1] + things, left, count=1, flags=re.I)
        return written(said) if said != left else None
    plain = fold(left)
    if _MORE_OF_IT.fullmatch(plain):
        return written(f'nêu chi tiết từng {things}')
    if left == question.strip(' ?.!') or not left or len(left.split()) > 7 or _ASKS[not left.isascii()].search(left) or not any(map(vietnamese_word, left.split())):
        return None
    labels, others, accented = [], other_documents(hits), not left.isascii()
    for document in dict.fromkeys(hit.document_id for hit in hits):
        own = tuple(hit for hit in hits if hit.document_id == document)
        foreign = own[0].external_document_id in others
        for group in _without_points(_groups(own)):
            if any(fold(caption(thing.name)) == plain for thing in group.things) or (_headed(left, group, accented) if foreign else _worded(left, group, accented) is not None):
                return None  # Another thing or another list, and no point of these.
            labels += [label for thing in group.things for label in _values(thing)]  # Of every thing, "Lương" of the post.
    # "Còn tích hợp thì sao" after "có mấy ca kiểm thử hệ thống" counts something else, unless the things have such a point.
    if not parsed and not any(f' {plain} ' in f' {fold(label)} ' for label in labels):
        return None
    return written(f'{left} của từng {things}')
