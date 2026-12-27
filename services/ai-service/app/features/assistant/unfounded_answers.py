"""An answer the document does not give: better "not found" than the nearest sentence dressed up as one.

Asked for something the document leaves out, a small model answers with what lies closest: the price of another room, the date for
the hour, the opening times for the goals. Asked to judge itself it rejects right answers just as often. What can be told without a
model is told here: the answer is of another kind than what was asked, speaks about the neighbour of what was asked, repeats the
question, or gives points of a list the document does not have. Anything less certain stays an answer.
"""
import re
import unicodedata

from app.features.assistant.assistant_grounding import words
from app.features.assistant.document_lists import _ideas, ideas_stated
from app.features.assistant.numbered_sections import _path
from app.features.assistant.table_evidence import fold

_GAP = re.compile(
    r'\b(?:khong|chua) (?:(?:duoc|he|co|thay|ro|dua ra) )*(?:de cap|nhac den|nhac toi|neu ro|neu cu the|cung cap)\b'
    r'|\b(?:khong|chua) (?:duoc |the |the duoc )?(?:biet|xac dinh)(?: ro| duoc)?\b[^.;]{0,40}\b(?:trong|tu|dua) |\b(?:co the |nen )?can (?:tra cuu|kiem tra|tim hieu|xem) them\b'
    r'|\bkhong the (?:tra loi|xac dinh|biet|cho biet|cung cap)\b|\bkhong co (?:du )?thong tin\b'
    r'|\b(?:khong|chua)\b[^.;]{0,60}\bnao (?:duoc )?(?:de cap|nhac|neu)\b|\bchua duoc [^.;]{0,20}\btrong (?:bien ban|tai lieu|bao cao|van ban)\b')
_COUNT_WORD = r'(?:mot|hai|ba|bon|nam|sau|bay|tam|chin|muoi|nua|duy nhat)'
_NO_COUNT = re.compile(r'\b(?:khong|chua|mien|toan bo|tat ca|moi|gap doi|gap ba)\b')
_CLOCK = re.compile(r'\d\s*(?:(?:gio|h|g|am|pm)(?![a-z])|[h:]\d)|\b(?:sang|trua|chieu|toi|dem|24/24|bat ky|ca ngay|dong cua|khong)\b')
_DURATION = re.compile(rf'(?:\d|\b{_COUNT_WORD})[^.;,]{{0,18}}?\b(?:phut|giay|gio|tieng|ngay|dem|tuan|thang|quy|nam|buoi|tiet|mua|vu|the ky|h|days?|hours?|months?|years?)\b'
                       r'|\b(?:ngay lap tuc|vinh vien|suot doi|khong (?:gioi han|thoi han|xac dinh)|den ngay|den het ngay|trong ngay)\b|\d{1,2}[/-]\d')
_SCHOOL = re.compile(r'\b(?:truong|dai hoc|hoc vien|cao dang|university|school|college|fpt)\b')
_SOMEONE = re.compile(
    r'\b(?:nguoi|ong|ba|anh|chi|em|thay|co|bac si|ky su|luat su|giam doc|truong|pho|nhan vien|thu ky|quan ly|quan tri|chu|ban|phong|bo phan|to|doi|nhom|don vi|co quan|'
    r'cong ty|doanh nghiep|hoi|hiep hoi|to chuc|uy ban|hoi dong|khach|thanh vien|hoi vien|hoc vien|sinh vien|nhan su|ky thuat vien|kiem toan|ben|phi cong|admin\w*|manager|director|'
    r'officer|pilot|lead\w*|staff|supervisor|khong ai|moi|tat ca|ke toan|bao ve|thu thu|tac gia|benh nhan|can bo|chuyen gia|nha|cha me|phu huynh|gia dinh|sa|aa)\b')
_YES_NO = re.compile(r'\b(?:khong|chua|phai khong|dung khong|a|ha|ko|hong|hok)$')
_SMALL = frozenset('la co duoc cua va o trong theo tai lieu nguon cac nhung nay do nay day thi ma de cho voi ve tu den ben phia ten thong tin bao cao hop dong noi dung '
                   'the an of and in to for'.split())
# Ideas a document names when it has them. A feature or a limit may be written down without the word.
_NAMED_ONLY = frozenset('GOAL RISK ASSUMPTION USECASE REFERENCE DELIVERABLE TERM RULE'.split())
_ENUMERATE = re.compile(r'^(?:hay |cho (?:toi|minh|em) (?:biet )?|xin |giup (?:toi|minh) )*(?:liet ke|neu|ke|trinh bay|danh sach|chi ra)\b')


def unfounded(hits, question, answer, quotes):
    """Why the answer is not one, or '' when nothing speaks against it."""
    # "AI dự đoán gì" is not "ai".
    asked, said = _plain(question if question.isupper() else re.sub(r'\bAI\b', 'trợ_lý', question)), _plain(answer)
    if _reports_a_gap(asked, said):
        return 'GAP'
    if _echo(asked, said, {quote.hit.title or '' for quote in quotes}):
        return 'ECHO'
    if _other_kind(asked, said, _names(answer) - _names(question)):
        return 'KIND'
    if _unnamed_idea(asked, hits):
        return 'IDEA'
    if _unwritten_subject(asked, hits):
        return 'SUBJECT'
    if _another_list(asked, hits, quotes):
        return 'LIST'
    if _made_up_row(question, answer, hits, quotes):
        return 'ROW'
    # "Quản lý là ông Tiệp phải không?" is well answered with another name.
    if not _YES_NO.search(asked.strip(' ?.!')) and _neighbour(question, answer, hits, [quote.quote for quote in quotes]):
        return 'NEIGHBOUR'
    if _another_event(question, hits, quotes) or _another_time(_spelled(question), quotes):
        return 'EVENT'
    return ''


def _plain(text):
    """Without accents, punctuation kept. "Máy hỏng", a lady named Mây or Ái must not read as "mấy" and "ai" when the accents were typed."""
    text = unicodedata.normalize('NFC', text).casefold()
    if not text.isascii():
        text = re.sub(r'\ba[íìỉĩị]\b|\b[áàảãạ]i\b', 'ai_', re.sub(r'\bm(?!ấ)[aáàảãạăâầẩẫậ]y\b', 'may_', text))
    return ''.join(char for char in unicodedata.normalize('NFD', text.replace('đ', 'd')) if unicodedata.category(char) != 'Mn')


def _names(text):
    return {' '.join(name) for name in re.findall(r'(\w+)\s+(\w+)', text) if all(word[0].isupper() and not word.isupper() for word in name)}


def _reports_a_gap(asked, said):
    """"Ngân sách không được đề cập trong báo cáo": true, but it is the standard not-found reply that says so."""
    first = re.split(r'(?<=[.!?])\s|\n', said.strip())
    if re.match(r'cau hoi (?:nay |tren |cua ban )?(?:de cap|hoi|yeu cau|lien quan|khong|can|ve|dang|co)\b', first[0]) and not asked.startswith('cau hoi'):
        return True  # It talks about the question instead of answering it.
    # "Chỉ có tên trung tâm. Các thông tin khác đều không được cung cấp."
    first = ' '.join(first[:2 if first[0].startswith('chi ') else 1])
    gap = _GAP.search(first)
    if not gap or _GAP.search(asked) or re.search(r'\bma $', first[:gap.start()]):
        return False
    # "Không, tài liệu chỉ nói …" may still settle a yes or no.
    return gap.start() <= 40 or not _YES_NO.search(asked.strip(' ?.!'))


def _echo(asked, said, titles):
    """"Ai ký bên phía Northgate?" answered "Northgate Biologics Ltd", or with the title of the document."""
    if _YES_NO.search(asked.strip(' ?.!')) or len(said) > 90 or re.search(r'\w (?:hay|hoac)(?: la)? \w', asked):  # "Web hay app?"
        return False
    given = set(re.findall(r'\w+', said)) - _SMALL
    known = set(re.findall(r'\w+', asked))
    named = not re.search(r'\b(?:ten|tieu de|tai lieu|van ban|noi ve|de tai|la gi|ve (?:viec|van de))\b', asked)
    return bool(given) and (given <= known or named and any(given <= known | set(fold(title).split()) for title in titles))


def _other_kind(asked, said, names):
    text = ' '.join(re.findall(r'[\w:/%]+', asked))
    if re.search(r'\bbao lau\b', text) and not _DURATION.search(said) and not re.search(r'\bbao lau\b.*\b(?:va|con|thi)\b', text):
        return True
    if re.search(r'\b(?:may gio(?! (?:mot|1|moi) )|gio nao)\b', text) and not _CLOCK.search(said):
        return True
    if re.match(r'(?:cho (?:toi|minh|em) )?(?:xin |hoi )?(?:dia chi )?(?:email|e mail)\b', text) and '@' not in said:
        return True
    if re.search(r'\btruong nao\b', text) and not _SCHOOL.search(said):
        return True
    if (count := re.search(r'\b(?:bao nhieu|may) (\w+)', text)) and not re.search(r'\d', said) and not _NO_COUNT.search(said):
        return not re.search(rf'\b{_COUNT_WORD} (?:\w+ )?{count[1]}\b|\b(?:mot|hai|ba|bon|nam|sau|bay|tam|chin|muoi) (?:\w+ )?(?:lan|ngay|thang|nam|gio|phan)\b', said)
    if re.match(r'(?:\w+ ){0,2}?ai \w', text) and not _YES_NO.search(text) and not re.search(r'\b(?:gi|nao|sao)\b', text):
        return not names and not _SOMEONE.search(said)
    return False


def _unnamed_idea(asked, hits):
    """"Nêu các rủi ro" of a document that has no risks: what it writes about anything else is not a list of them."""
    if not _ENUMERATE.match(asked) and not re.search(r'\b(?:nhung|cac)\b.*\b(?:nao|gi)\b', asked):
        return False
    ideas = _ideas(' '.join(words(asked)))[0] & _NAMED_ONLY
    return bool(ideas) and not ideas & set().union(*(ideas_stated(hit.content) for hit in hits))


def _neighbour(question, answer, hits, evidence):
    """The row of another class, or "Phòng Mai chứa 80 người" for Phòng Đào."""
    shown = unicodedata.normalize('NFC', '\n'.join(evidence))
    question, answer = (unicodedata.normalize('NFC', text) for text in (question, answer))
    for match in re.finditer(r'(?<!\w)(?=([^\W\d_]{2,}) ([^\W\d_]+)(?!\w))', question):
        head, name = match[1], match[2]
        if not name[0].isupper() or match.start() and head[0].isupper():  # "Nhật Tân" is one name.
            continue
        others = {other for other in re.findall(rf'(?<!\w)(?i:{head}) ([^\W\d_]+)(?!\w)', answer) if other[0].isupper()}
        if others and name not in others and not re.search(rf'(?<!\w){name}(?!\w)', shown + answer, re.I):
            return True
    cited = [_cells(line) for text in evidence for line in text.splitlines() if ' | ' in line]
    if not cited or any(' | ' not in text for text in evidence):
        return False
    rows = [_cells(line) for hit in hits for line in hit.content.splitlines() if ' | ' in line]
    asked = f" {' '.join(re.findall(r'\w+', question.casefold()))} "
    named = lambda cells: {value for value in cells[:1] if len(value[1].split()) > 1 and f' {value[1]} ' in asked}
    wanted = set().union(*(named(cells) for cells in rows if cells))
    return bool(wanted) and all(cells and cells[0][0] in {label for label, _ in wanted}
                                and not any(value in text for _, value in wanted for _, text in cells) for cells in cited)


def _cells(line):
    """(label, value) of a row, spelled alike."""
    pairs = [cell.partition(':') for cell in unicodedata.normalize('NFC', line).split(' | ')]
    return [(label.strip().casefold(), ' '.join(re.findall(r'\w+', value.casefold()))) for label, colon, value in pairs if colon]


_WHEN_WHERE = re.compile(r'\b(?:ở đâu|tại đâu|đi đâu|đến đâu|chỗ nào|địa điểm nào|khi nào|bao giờ|lúc nào|ngày nào|ngày mấy|mấy giờ|giờ nào)\b')
_VIETNAMESE = re.compile(r'[ăâđêôơưạảấầẩẫậắằẳẵặẹẻẽếềểễệỉịọỏốồổỗộớờởỡợụủứừửữựỳỵỷỹ]')
_PLAIN_WORDS = frozenset('được là thì có ở tại vào lúc diễn ra tổ chức bắt đầu kết thúc nằm sẽ đã của và các những cho trong khi nào đâu mấy ngày giờ bao hỏi'.split())


def _in_vietnamese(text):
    """An English document is told in Vietnamese, so its words prove nothing. "Cột A" is the label of the service, not of the document."""
    found = re.findall(r'[^\W\d_]+', re.sub(r'\bCột [A-Z]+:', ' ', unicodedata.normalize('NFC', text)).casefold())
    return sum(bool(_VIETNAMESE.search(word)) for word in found) > .3 * len(found)


def _another_event(question, hits, quotes):
    """"Hội chợ tổ chức ở đâu" answered with the room of the meeting: the document speaks of the fair, but not in what was cited."""
    asked = _spelled(question)
    if not (match := _WHEN_WHERE.search(asked)) or not all(_in_vietnamese(quote.hit.content) for quote in quotes):
        return False
    subject = asked[:match.start()].split()
    pairs = {f' {first} {second} ' for first, second in zip(subject, subject[1:]) if not {first, second} & _PLAIN_WORDS}
    text = ' '.join(_spelled(hit.content) for hit in hits)
    known = {pair for pair in pairs if pair in f' {text} '}
    return bool(known) and not any(pair in f' {_spelled(_around(quote))} ' for quote in quotes for pair in known)


_TIMES = tuple(re.compile(rf'\b(?:{names})\b') for names in (
    'năm sau|năm tới|năm kế tiếp|next year', 'tháng sau|tháng tới|next month', 'năm ngoái|năm trước|last year|previous year', 'lần trước|kỳ trước|previous'))


def _another_time(asked, quotes):
    """Where next year's trip goes is not told by where this year's went."""
    return any(name.search(asked) and not any(name.search(_spelled(_around(quote))) for quote in quotes) for name in _TIMES)


def _around(quote):
    """The cited words, the sentences just before them and the headings they stand under."""
    content, start = quote.hit.content, max(quote.hit.content.find(quote.quote), 0)
    return ' '.join((quote.hit.title or '', *_path(quote.hit), content[max(0, start - 200):start], quote.quote))


def _spelled(text):
    return ' '.join(re.findall(r'\w+', unicodedata.normalize('NFC', text).casefold()))


# What a question may be about, with every way a document would put it. None of them anywhere: the document says nothing about it.
# Only subjects with few names belong here. "Bảo hành" does not: a policy may just say that a machine "is covered for 24 months".
_SUBJECTS = tuple((re.compile(rf'\b(?:{asked})\b'), re.compile(rf'(?<!\w)(?:{written})', re.I)) for asked, written in (
    ('ngan sach|kinh phi|du toan', r'ngân sách|kinh phí|dự toán|tổng|chi phí|quỹ|vốn|tài trợ|hết \d|budget|fund|total|spen[dt]|cost of|costs? estimate|estimated cost|financ|grant'),
    ('ngon ngu lap trinh', r'ngôn ngữ|programming|language|java|python|kotlin|typescript|php\b|dart\b|golang|ruby|swift\b|c#|c\+\+|\.net\b|rust\b|flutter|react|node|spring|laravel|angular|vue|django|stack|framework|back.?end|front.?end|công nghệ|technolog|(?:written|built|coded|developed|implemented) (?:in|with|using)|(?:viết|xây dựng|phát triển|lập trình) bằng'),
    ('(?:co so du lieu|csdl|database) (?:gi|nao)|he quan tri co so du lieu',
     r'postgres|\w*sql|sqlite|mongo|oracle|redis|maria ?db|firebase|firestore|dynamo|cassandra|supabase|access\b|\w+ ?db\b|database (?:is|engine|server)|cơ sở dữ liệu (?:là|dùng)'),
    ('dia chi(?! (?:email|e mail|mail|web|website|ip|url|trang))',
     r'địa chỉ|address|đường|phố\b|phường|quận|huyện|xã\b(?! hội)|thôn|ấp\b|lô\b|khu\b|tầng|tòa|toà|tỉnh|thành phố|tp\b|street|st\.|road\b|avenue|floor|building|district|city|located'),
    ('muc luong|tien luong|luong (?:thang|bao nhieu)', r'lương|thù lao|thu nhập|phụ cấp|trợ cấp|salar|wages?\b|pay|paid|remunerat|stipend|compensat|earn'),
    ('dat coc|tien coc', r'cọc|deposit|ký quỹ|ký cược|đảm bảo|bảo đảm|advance|retainer|security'),
    ('hoan (?:tien|phi|hoc phi|hoi phi)|chinh sach hoan', r'hoàn (?!thành|toàn|cảnh|thiện|chỉnh|tất|hảo)|trả lại|lấy lại|nhận lại|bảo lưu|refund|reimburs|money back|repa|return|credit'),
    # How long the contract runs. "Chậm quá 30 ngày thì chấm dứt" and "02 tháng tiền thuê" do not tell it.
    ('thoi han (?:cua )?(?:thue|cho thue|hop dong|hieu luc)|hop dong (?:nay )?(?:co )?(?:thoi han|hieu luc|keo dai)|thue (?:trong )?bao lau',
     r'thời hạn|thời gian|hiệu lực|kỳ hạn|niên hạn|kéo dài|vô hạn|(?:đến|tới) (?:hết |cuối )?(?:ngày|tháng|năm|\d)|(?:\d+|(?<!đồng )(?<!triệu )một|hai|ba|bốn|năm|sáu|mười)\)? (?:năm|tháng)(?! tiền)|(?:năm|tháng) kể từ'
     r'|\bterms?\b|duration|period|expir|valid|effective|until|years?\b|months?\b|weeks?\b'),
))


def _unwritten_subject(asked, hits):
    """"Ngân sách của dự án" of a charter without a budget: the model offers the price of some tool it mentions."""
    text = ' '.join(re.findall(r'[\w]+', asked))
    if _YES_NO.search(text):
        return False
    whole = None
    for subject, written in _SUBJECTS:
        if subject.search(text):
            whole = whole or unicodedata.normalize('NFC', '\n'.join(hit.content for hit in hits))
            # A document typed without accents is compared without them.
            if not written.search(whole) and (_in_vietnamese(whole) or not re.search(_plain(written.pattern), _plain(whole))):
                return True
    return False


def _another_list(asked, hits, quotes):
    """The limits asked for are not in the document; what is cited stands under "Risks"."""
    if not _ENUMERATE.match(asked):
        return False
    besides = {'PROJECT', 'INFORMATION', 'SCOPE'}
    ideas = _ideas(' '.join(words(asked)))[0] - besides
    under = [_ideas(fold(' . '.join(_path(quote.hit))))[0] - besides for quote in quotes]
    return bool(ideas) and bool(under) and all(named and not named & ideas for named in under) and not ideas <= set().union(
        *(ideas_stated(hit.content) for hit in hits))


def _made_up_row(question, answer, hits, quotes):
    """"Trứng được giữ 2 ngày" cited from the row of the vegetables: the answer puts a word of the question on somebody else's row."""
    rows = [_cells(quote.quote) for quote in quotes if ' | ' in quote.quote]
    if not rows or len(rows) != len(quotes) or not all(_in_vietnamese(quote.hit.content) for quote in quotes):
        return False
    said, written = set(_spelled(answer).split()), set(_spelled(' '.join(hit.content for hit in hits)).split())
    new = {word for word in _spelled(question).split() if word in said and word not in written and len(word) > 2 and word not in _USUAL}
    return bool(new) and all(cells and cells[0][1] and not set(cells[0][1].split()) & said for cells in rows)


_USUAL = _PLAIN_WORDS | frozenset('nhiêu người trong được phải cần thì tiền phần trăm với loại này mỗi lâu nhất hết đến từ'.split())
