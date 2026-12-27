"""What a document asks of somebody, what it advises, and who may take part: "nhà máy sữa phải làm gì", "tài liệu khuyên gì", "lớp 5 có được không".

A small model finds the sentence that has the words of the question. Such a question has none of them: the advice stands below
"IV. Advice" without the word itself, and "lớp 5" is outside "từ lớp 6 đến lớp 12". The server reads the rules by their form.
"""
import re

from app.core.vietnamese_policy import fold
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.grounded_reader import other_documents, outdated
from app.features.assistant.numbered_sections import caption
from app.features.assistant.question_reasoning import asks_verdict
from app.features.assistant.translated_topics import Found, Wording, _lines, _meant, _parts, _quoted, in_english

_WHAT = r'(?:làm )?(?:những |các )?(?:gì|việc gì|việc nào|điều gì|như thế nào|thế nào)'
_DUTY = re.compile(rf'(?:thế |vậy |còn )*(?P<who>.+?) (?:thì )?(?P<how>không được(?: phép)?|bị cấm|phải|cần phải|cần|nên|có (?:các |những )?(?:trách nhiệm|nghĩa vụ|nhiệm vụ|quyền)|chịu trách nhiệm|được(?: phép| quyền)?) {_WHAT}'
                   rf'|(?:trách nhiệm|nghĩa vụ|nhiệm vụ) của (?P<whose>.+?) (?:là |gồm |bao gồm |có )*(?:những |các )?(?:gì|việc gì)')
_FORBIDS, _ALLOWS = re.compile('không được|bị cấm'), re.compile('được|quyền')
_ADVICE = re.compile(r'(?:thế |vậy |theo )*(?:tài liệu|báo cáo|văn bản|tác giả|nhóm(?: tác giả| nghiên cứu)?|bài viết|nghiên cứu|đề án|kế hoạch|file)?(?: này| đó| trên)? ?(?:có |đã |đưa ra |rút ra |nêu )*(?:những |các |lời |phần )*'
                     r'(?P<what>khuyên|khuyến nghị|khuyến cáo|kiến nghị|đề nghị|đề xuất|gợi ý|kết luận|cảnh báo|lưu ý)(?: người đọc| mọi người| chúng ta| ta| rằng| nên| cần| phải| là| ra| về| làm| gồm| những| các| điều| việc| ý| của (?:tài liệu|báo cáo|tác giả)(?: này)?)*'
                     r'(?: (?:gì|sao|thế nào|như thế nào|nào|điều gì))?(?: (?:không|vậy|thế))?')
_KINDS = {'advice': ('khuyên|khuyến nghị|khuyến cáo|kiến nghị|đề nghị|đề xuất|gợi ý', r'advice|recommend\w*|suggest\w*|next steps?|proposals?|(?:what|things) to do(?: next)?|improvements?|khuyen nghi|khuyen cao|kien nghi|de xuat|de nghi|loi khuyen|goi y|giai phap'),
          'conclusion': ('kết luận', r'conclusions?|concluding remarks|closing remarks|summary|ket luan|tong ket'),
          'warning': ('cảnh báo|lưu ý', r'warnings?|cautions?|precautions?|important notes?|safety(?: notes?| warnings?)?|canh bao|luu y|chu y|can luu y')}
_SAYS = {'advice': re.compile(r"\b(?:should|ought to|recommend\w*|advis\w+|suggest\w*)\b|(?<!\w)(?:nên(?! kinh tế)|khuyến nghị|khuyến cáo|kiến nghị|đề nghị|đề xuất)(?!\w)", re.I),
         'conclusion': re.compile(r'\b(?:in conclusion|we conclude|to conclude|concluded? that)\b|(?<!\w)(?:kết luận|tóm lại)(?!\w)', re.I),
         'warning': re.compile(r'\b(?:warning|caution|beware|never|danger\w*|do not)\b|(?<!\w)(?:cảnh báo|lưu ý|chú ý|cẩn thận|tuyệt đối)(?!\w)', re.I)}
_MUST = r"must|shall|should|ought to|(?:has|have|had) to|needs? to|(?:is|are) (?:required|expected|obliged) to|(?:is|are) responsible for|will"
_MODAL = {  # {what is asked: how a sentence says it, the subject in front}
    'forbid': re.compile(r"^(?P<who>.{2,70}?)\s+(?:(?:must|may|shall|should|can|could) (?:not|never)|cannot|can't|mustn't|(?:is|are) (?:not allowed|forbidden|prohibited|banned)|không được|không nên|bị cấm|nghiêm cấm|cấm)(?!\w)", re.I),
    'allow': re.compile(r"^(?P<who>.{2,70}?)\s+(?:(?:may|can)(?! not)|(?:is|are) (?:allowed|entitled|permitted) to|(?<!không )được(?! (?:tính|chia|gọi|đặt|làm bằng))|có quyền|có thể)(?!\w)", re.I),
    'oblige': re.compile(rf"^(?P<who>.{{2,70}}?)\s+(?:(?:{_MUST})(?! (?:not|never))|(?<!không )phải|cần|nên|có (?:trách nhiệm|nghĩa vụ|nhiệm vụ)|chịu trách nhiệm)(?!\w)", re.I)}
_SENTENCE = re.compile(r'(?<=[.!?;])\s+(?=\S)')
_LEAD = re.compile(r'^\W*(?:\d+(?:\.\d+)*[.)]\s*)?(?:[A-Z]{1,4}-?\d+\s*:\s*)?')
_NOUNS = {'lop': 'grades?|class(?:es)?|years?', 'tang': 'floors?|levels?', 'tuoi': 'ages?|aged', 'phong': 'rooms?', 'cap': 'levels?|grades?', 'bac': 'levels?|grades?|steps?', 'hang': 'class(?:es)?|ranks?|categor(?:y|ies)|tiers?',
          'tuan': 'weeks?', 'khoa': 'cohorts?|intakes?', 'trang': 'pages?', 'khu': 'zones?|areas?', 'lo': 'lots?|batch(?:es)?', 'so': 'numbers?', 'buoi': 'sessions?', 'chang': 'stages?', 'giai doan': 'phases?|stages?', 'toa': 'blocks?|buildings?', 'cua': 'gates?|doors?'}


def _sentences(part):
    for start, line in _lines(part):
        if ' | ' in line:
            continue
        position = 0
        for sentence in _SENTENCE.split(line):
            position = line.find(sentence, position)
            yield start + position, sentence.strip()


def _smallest(parts, sentence, hit):
    return min((part for part in parts if sentence in part.text.value and any(one is hit for one in part.section.hits)), key=lambda part: len(part.text.value), default=None)


def _told(hits, parts, sentences, lead=''):
    """[(hit, text, quotes)] of whole sentences below the headings they stand under."""
    lines, quotes, last = [], [], None
    for sentence in dict.fromkeys(sentences):
        hit = next((hit for hit in hits if sentence in hit.content), None)
        if hit is None:
            continue
        part = _smallest(parts, sentence, hit)
        place = f'“{_quoted(part.section.label)}”' if part else 'tài liệu'
        if place != last:
            lines.append(f'Tài liệu viết ở {place}:' if last is None else f'Ở {place}:')
            last = place
        lines.append(sentence if re.match(r'\s*[•*–-]\s', sentence) else f'- {sentence}')
        quotes.append(EvidenceQuote(hit, sentence))
    return [(quotes[0].hit, '\n'.join([*filter(None, (lead,)), *lines]), quotes)] if quotes else None


def _advised(wording, hits, parts, question):
    """"Tài liệu khuyên làm gì": the part called "Advice" or "Kiến nghị", else the sentences that advise something."""
    match = _ADVICE.fullmatch(wording.bare())
    if not match or match['what'] in ('gợi ý', 'đề nghị', 'đề xuất', 'lưu ý') and not re.search(r'(?<!\w)(?:gì|nào|sao|những|các)(?!\w)', wording.text):
        return None
    kind = next(kind for kind, (words, _) in _KINDS.items() if re.fullmatch(words, match['what']))
    headed = [part for part in parts if re.fullmatch(rf'(?:.* )?(?:{_KINDS[kind][1]})(?: .*)?', fold(caption(part.section.label))) and len(caption(part.section.label).split()) <= 7]
    headed = [part for part in headed if not any(other is not part and part.section.above[:len(other.section.above) + 1] == (*other.section.above, other.section.label) for other in headed)]
    if 0 < len(headed) <= 2:
        return Found(shown=tuple((part.section, part.text) for part in headed))
    said = [sentence for part in parts for _, sentence in _sentences(part) if _SAYS[kind].search(sentence) and not outdated(sentence, question)]
    rows = _told(hits, parts, said) if 0 < len(dict.fromkeys(said)) <= 6 else None
    return Found(rows=tuple(rows)) if rows else None


async def _duties(grounded, command, wording, hits, parts, foreign, question):
    """"Nhà máy sữa phải làm gì": every sentence that says what it must or should do."""
    match = _DUTY.fullmatch(wording.bare())
    if not match:
        return None
    who = re.sub(r'^(?:các|những|mỗi|một|theo tài liệu|theo quy định|trong tài liệu) ', '', (match['who'] or match['whose']).strip())
    how = match['how'] or 'phải'
    # "Khi trời mưa phải làm gì", "muốn vay thì phải làm gì": a case, not somebody.
    if len(who.split()) > 6 or re.search(r'(?<!\w)(?:khi|nếu|muốn|để|trước|sau|trong|ngoài|lúc|vì sao|tôi|mình|em|ta|bị|mà|đến|từ|ai|nào|gì)(?!\w)', who):
        return None
    kind = 'forbid' if _FORBIDS.search(how) else 'allow' if _ALLOWS.search(how) else 'oblige'
    rules = {}
    for part in parts:
        for _, sentence in _sentences(part):
            if (rule := _MODAL[kind].match(_LEAD.sub('', sentence))) and not outdated(sentence, question):
                subject = re.sub(r'^(?:(?:the|every|each|all|any|a|an|các|mọi|mỗi|tất cả|những)\s+)+', '', re.split(r'[,:]\s', rule['who'])[-1].strip(), flags=re.I)
                rules.setdefault(subject, []).append(sentence)
    named = [subject for subject in rules if fold(subject) == fold(who)] or [subject for subject in rules if f' {fold(who)} ' in f' {fold(subject)} ' and len(subject.split()) <= len(who.split()) + 3]
    if not named and foreign and rules:
        named = await _meant(grounded, command, [who], [subject for subject in rules if len(subject.split()) <= 6], near=True)
    said = list(dict.fromkeys(sentence for subject in named for sentence in rules[subject]))
    return _told(hits, parts, said) if 0 < len(said) <= 8 else None


def _in_order(question, hits, parts):
    """"Lớp 5 có được xin học bổng không": outside "từ lớp 6 đến lớp 12". Inside it other conditions may still count, so the rule is only quoted."""
    if not asks_verdict(question) or re.search(r'(?<!\w)(?:không được|cấm|trừ|chưa được|đúng không|phải không)(?!\w)', question.casefold()):
        return None
    asked = [match for match in re.finditer(r'(?<![\w.,/])(?P<noun>[^\W\d_]+(?: [^\W\d_]+)?) (?P<at>\d{1,4})(?![\w.,/%:]|\s*(?:%|[-–]\s*\d))', question) if _noun(match['noun'])]
    if len(asked) != 1 or len(re.findall(r'\d+', question)) != 1:
        return None
    noun, at, found = _noun(asked[0]['noun']), int(asked[0]['at']), {}
    called = rf'(?:{noun}|{_NOUNS[noun]})'
    for part in parts:
        for _, sentence in _sentences(part):
            text = fold(sentence)
            for span in re.finditer(rf'(?<!\w){called} (\d{{1,4}})(?: (?:den|toi|to|through|and) |\s*[-–]\s*)(?:het |the )?(?:{called} )?(\d{{1,4}})(?!\w)', text):
                found.setdefault(sentence, (int(span[1]), int(span[2])))
    if len(found) != 1:
        return None
    (sentence, (first, last)), = found.items()
    if first >= last or first <= at <= last:
        return None
    return _told(hits, parts, [sentence], 'Không.')


_LIMIT_UNITS = {'nguoi': 'people|persons?|members?|participants?|guests?|passengers?|students?|employees?', 'gio': 'hours?|h', 'tieng': 'hours?|h', 'phut': 'minutes?|mins?', 'ngay': 'days?', 'tuan': 'weeks?', 'thang': 'months?', 'nam': 'years?', 'tuoi': 'years? old|years? of age|years?',
                'kg': 'kgs?|kilos?|kilograms?', 'ky': 'kg', 'km': 'km|kilometers?|kilometres?', 'met': 'm|meters?|metres?', 'trieu': 'million', 'trang': 'pages?', 'cuon': 'books?|copies|items?', 'quyen': 'books?|copies|items?', 'lan': 'times?', 've': 'tickets?', 'mb': 'mb', 'gb': 'gb'}
_MOST = r'(?:toi da|nhieu nhat|cao nhat|lau nhat|khong qua|khong vuot qua|khong duoc qua|up to|at most|(?:no|not) more than|(?:a )?maximum(?: of)?|not exceed(?:ing)?)'
_LEAST = r'(?:toi thieu|it nhat|thap nhat|at least|(?:no|not) less than|(?:a )?minimum(?: of)?)'
_STEMS = re.compile(r'(?<=[a-z]{3})(?:ing|ed|es|s)\b')


async def _outside(grounded, command, question, hits, parts, foreign):
    """"Nhóm 10 người có đặt được không" of "mỗi nhóm có từ 3 đến 8 người": outside the limits. Inside them other conditions may still count."""
    if not asks_verdict(question) or re.search(r'(?<!\w)(?:không được|cấm|trừ|chưa được|đúng không|phải không|hơn|dưới|trên|ít nhất|tối đa|tối thiểu)(?!\w)', question.casefold()):
        return None
    asked = [match for match in re.finditer(r'(?<![\w.,/])(\d{1,4}) (\w+)', fold(question)) if match[2] in _LIMIT_UNITS]
    if len(asked) != 1 or len(re.findall(r'\d+', question)) != 1:
        return None
    at, unit = int(asked[0][1]), rf'(?:{asked[0][2]}|{_LIMIT_UNITS[asked[0][2]]})(?!\w)'
    span = re.compile(rf'(?<!\w)(?P<first>\d{{1,4}})(?: (?:{unit} )?(?:den|toi|to|and|through) |\s*[-–]\s*)(?P<last>\d{{1,4}}) {unit}')
    most = re.compile(rf'(?<!\w){_MOST} (?:la |len den )?(?P<last>\d{{1,4}}) {unit}')
    least = re.compile(rf'(?<!\w){_LEAST} (?:la )?(?P<first>\d{{1,4}}) {unit}|(?<!\w)(?P<over>\d{{1,4}}) {unit} (?:tro len|or (?:more|older|over|above))')
    limits = []
    for part in parts:
        for _, sentence in _sentences(part):
            text = fold(sentence)
            found = [match for form in (span, most, least) for match in form.finditer(text)]
            if len(found) == 1 and found[0].re is not least and re.search(r'\b(?:truoc|before|prior|in advance|ahead|beforehand)\b', text):
                continue  # "Free up to 4 hours before it starts" is a limit from below, "book up to 7 days in advance" one from above.
            if len(found) == 1 and not outdated(sentence, question) and not re.search(r'\b(?:neu|khi|if|when|unless|tru|except|khong nhan)\b', text):
                limits.append((sentence, text, found[0]))
    if not limits:
        return None
    said = fold(question)
    if foreign:
        said = fold(await in_english(grounded, command, re.sub(r'(?<!\w)(?:có|được|không|\d+)(?!\w)', ' ', question).strip(' ?')))
    wanted = _telling(said) - _telling(asked[0][0])
    # "Nhóm từ 10 đến 20 người được giảm 5%" limits the discount and not who may come: what follows a limit is what it is about.
    near = {sentence: wanted & (_telling(text[match.end():]) or _telling(text[:match.start()])) for sentence, text, match in limits}
    best = max(near.values(), key=len)
    chosen = {sentence: (text, match) for sentence, text, match in limits if best and len(near[sentence]) == len(best)}
    if len(chosen) != 1:
        return None
    (sentence, (_, match)), = chosen.items()
    given = match.groupdict()
    first, last = given.get('first') or given.get('over'), given.get('last')
    if (not first or at >= int(first)) and (not last or at <= int(last)):
        return None
    return _told(hits, parts, [sentence], 'Không.')


def _telling(text):
    """The words that say what a rule is about, without endings."""
    return {word for word in re.findall(r'[a-z]{2,}', _STEMS.sub('', text))} - _LITTLE


_LITTLE = frozenset('co duoc khong phai la va hoac cua cho trong o tai moi cac nhung mot se da dang thi ma nay do theo toi minh em chung ta the vay a nhi voi ve tu den toi da it nhat can nen gom chi hon '
                    'the an of to in on for and or is are be can may must have ha with by from at per each every this that it only'.split())


def _noun(words):
    """The noun in front of a number that puts things in an order: "lớp" of "học sinh lớp 5"."""
    said = fold(words).split()
    return next((name for name in (' '.join(said), said[-1]) if name in _NOUNS), '')


async def rule_answer(grounded, command, question, hits):
    """Found, or None when no rule answers the question for certain. One document at a time: which of several is meant is not for this reader."""
    wording = Wording(question, hits)
    if not wording.accented or not wording.hits or len({hit.document_id for hit in wording.hits}) != 1:
        return None
    hits, parts = wording.hits, _parts(wording.hits)
    if found := _advised(wording, hits, parts, question):
        return found
    foreign = bool(other_documents(hits))
    rows = await _duties(grounded, command, wording, hits, parts, foreign, question) or _in_order(question, hits, parts) or await _outside(grounded, command, question, hits, parts, foreign)
    return Found(rows=tuple(rows)) if rows else None
