"""A code or an abbreviation of a document: "N-01 là gì", "VU là gì", "BM02 dùng để làm gì".

To a small model "N-01" is as near to "Figure 1" as to anything else, and "p95" is whatever it remembers of it. Here the server
looks the term up: what it stands for, the line or row that defines it, and else the places that mention it, said openly.
"""
import re

from app.core.errors import ErrorCode, ExecutionError
from app.core.vietnamese_policy import fold
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.document_sections import section_text
from app.features.assistant.numbered_sections import document_reference, scoped_hits
from app.features.assistant.translated_topics import _MEASURES, _parts, _plain, _quoted, _where

_TERM = r'(?=[\w./-]*[^\W\d_])[^\W_]+(?:[./_-][^\W_]+)*'
# "Mục tiêu N-01 là gì": what stands in front of a code only says what kind of thing it is.
_KIND = (r'(?:(?:cho\s+(?:tôi|mình|em)\s+(?:hỏi|biết)|vậy|thế|còn|theo\s+tài\s+liệu,?|trong\s+tài\s+liệu,?|mã|mã\s+số|ký\s+hiệu|kí\s+hiệu|chữ|từ|cụm\s+từ|thuật\s+ngữ|khái\s+niệm|viết\s+tắt|mục\s+tiêu|yêu\s+cầu|chỉ\s+số|tiêu\s+chí|chỉ\s+tiêu|bước|ca|ca\s+kiểm\s+thử|case|test\s+case|test|trường\s+hợp|tính\s+năng|chức\s+năng|use\s+case|khu|kho|phòng|biểu\s+mẫu|mẫu|form|điều\s+kiện|quy\s+tắc|rủi\s+ro|giới\s+hạn|hạng\s+mục|lỗi|thiết\s+bị|máy|gói|tuyến|mục|số)\s+)*')
_ASKS = (re.compile(rf'{_KIND}(?P<term>{_TERM})(?:\s+(?:trong|ở)\s+(?:tài liệu|báo cáo|văn bản|file|bảng)(?:\s+(?:này|trên|đó))?)?\s+(?:(?:có\s+)?nghĩa\s+là|được\s+hiểu\s+là|là\s+(?:chữ\s+|từ\s+)?viết\s+tắt\s+(?:của|cho)(?:\s+(?:từ|cụm\s+từ|chữ|những\s+từ))?|'
                    r'viết\s+tắt\s+(?:của|cho|là|từ)(?:\s+(?:từ|cụm\s+từ|chữ))*|là|nói|ghi|quy\s+định|yêu\s+cầu|mô\s+tả|dùng\s+để\s+làm|dùng\s+làm|để\s+làm|chỉ|nói\s+về|nghĩa)\s+(?:cái\s+|về\s+|điều\s+|những\s+)?(?:gì|chi|sao)(?:\s+(?:vậy|thế|ạ|nhỉ|trong\s+tài\s+liệu))*', re.I),
         re.compile(rf'(?:(?:hãy|cho\s+(?:tôi|mình|em)|giúp(?:\s+(?:tôi|mình|em))?|nêu|nói)\s+)*(?:giải\s+thích|ý\s+nghĩa|định\s+nghĩa|khái\s+niệm|nghĩa|nội\s+dung|chi\s+tiết)(?:\s+(?:của|về|rõ|giúp|cho\s+tôi|từ|chữ|mã|thuật\s+ngữ|chỉ\s+số|ký\s+hiệu))*\s+(?P<term>{_TERM})(?:\s+(?:là\s+gì|ạ|nhé|giúp\s+(?:tôi|mình|em)))?', re.I))
_GLOSSARY = re.compile(r'\b(?:terms?|abbreviations?|acronyms?|definitions?|meaning|description|thuat ngu|viet tat|ky hieu|giai thich|y nghia|dinh nghia|dien giai)\b')
_MANY = 8  # A word such as "AI" in every other sentence: nothing for certain.
_CUT = re.compile(r'(?<=[.!?])\s+(?=[A-ZĐÀ-Ỹ])')
_UNIT_NAMES = {_plain(name) for names in _MEASURES for name in re.split(r'\|', re.sub(r'\(\?:.*?\)\??', '', names))}


def _spelled(term):
    """The term as documents write it: "N01" is "N-01", "VU" also "VUs"."""
    parts = [part for part in re.split(r'[./_-]', term) if part]
    if len(parts) == 1 and (split := re.fullmatch(r'([^\W\d_]+)(\d+)', term)):
        parts = list(split.groups())
    body = r'[./_ -]?'.join(rf'0*{part.lstrip("0") or "0"}' if part.isdigit() else re.escape(part) for part in parts)
    return re.compile(rf"(?<![\w/-])(?<!\d\.){body}{'s?' if not term[-1].isdigit() else ''}(?![\w]|[-/]\w|\.\d)", re.I if any(char.isdigit() for char in term) else 0)


def _written(spelled, hits, coded):
    """It stands there; "ĐVGS" in capitals among other words, for "XÂY CẦU" in a title does not make "cầu" an abbreviation."""
    return any(spelled.search(line) for hit in hits for line in hit.content.splitlines() if coded or not line.isupper())


def asked_term(question, hits):
    """(the term, how it is written, the hits of the document asked about); None when the question is about no code or abbreviation of it."""
    scope, _ = scoped_hits(question, hits, document_reference(section_text(question)))
    for form in _ASKS:
        match = form.fullmatch(question.strip().rstrip('?!. '))
        if not match:
            continue
        term = match['term']
        coded = bool(re.search(r'\d', term) and not re.fullmatch(r'\d+(?:[.,]\d+)*[^\W\d_]+', term))
        # "vu là gì" may be typed small; the document writes "VU".
        if not coded and not 2 <= len(term) <= 8:
            continue
        spelled = _spelled(term if coded else term.upper())
        written = _written(spelled, scope, coded)
        if not written and not coded and term[-1:] in 'sS' and len(term) > 2:  # "VUs" of a document that writes "VU".
            spelled = _spelled(term[:-1].upper())
            written = _written(spelled, scope, coded)
        if coded and re.fullmatch(r'[A-Za-z]{0,6}[./_-]?\d{1,4}(?:[./_-]?[\w]{1,8})*', term) or not coded and (written or term.isupper() and not question.isupper()):
            if coded and re.match(r'(?:covid|sars|h\dn)', term, re.I) or fold(term) in _UNIT_NAMES and not written:
                return None
            return term, spelled, scope or hits
    return None


def _expansion(term, line, spelled):
    """"virtual users" for "virtual users (VUs)", "Virtual User" for "VU (Virtual User)", "" when the line says nothing of it."""
    letters = re.sub(r'[^a-z]', '', _plain(term.casefold()))
    for match in spelled.finditer(line):
        if (inside := re.match(r'\s*\(([^()\d][^()]{2,80})\)', line[match.end():])) and _follows(letters, _firsts(inside[1])) and _firsts(inside[1])[:1] == [letters[:1]]:
            return inside[1].strip()
        if line[:match.start()].endswith('(') and line[match.end():match.end() + 1] in (')', ',', ';', ':'):
            words = re.findall(r"[^\W\d_][\w'-]*", re.split(r'[.,;:()]', line[:match.start() - 1])[-1])
            for size in range(len(letters), min(len(words), len(letters) + 4) + 1):
                said = words[-size:]
                first = _firsts(' '.join(said))
                if first[0] == letters[:1] and _follows(letters.removesuffix('s') if term.endswith('s') else letters, first):
                    return ' '.join(said)
    return ''


def _firsts(text):
    return [_plain(word[0].casefold()) for word in re.findall(r"[^\W\d_][\w'-]*", text)]


def _follows(letters, first):
    """The letters are the first ones of these words in their order; small words may be left out."""
    rest = iter(first)
    return all(letter in rest for letter in letters)


def coded_term(question, hits):
    """[(hit, text, quotes)] about the code or abbreviation asked for, None for any other question."""
    asked = asked_term(question, hits)
    if not asked:
        return None
    term, spelled, scope = asked
    said, places = {}, 0
    for hit in scope:
        for line in hit.content.splitlines()[1:]:
            line = line.strip()
            if not spelled.search(line):
                continue
            if ' | ' in line and ': ' not in line:
                continue
            places += 1
            if ' | ' in line:
                cells = [cell.partition(': ')[::2] for cell in line.split(' | ')]
                own = any(spelled.fullmatch(value.strip()) for _, value in cells)
                # "Service: AI | Test cases: 90" says nothing about AI; "LT-03" is the name of its row.
                rank = 1 if own and (re.search(r'\d', term) or any(_GLOSSARY.search(_plain(name.casefold())) for name, _ in cells)) else 5
                said.setdefault(line, (rank, hit, line, ''))
                continue
            for sentence in _CUT.split(line):
                if not (found := spelled.search(sentence)):
                    continue
                opens = re.match(r'\W*(?:\w+ )?$', sentence[:found.start()]) and re.match(r'(?:\s*\([^()]*\))?\s*(?:[:=–]|-\s|\b(?:là|gồm|nghĩa là|quy định|is|are|means?|stands? for|counts?|refers? to|describes?|covers?)\b)', sentence[found.end():])
                full = _expansion(term, sentence, spelled)
                inner = re.match(r'\s*[:=]\s*[^\s;)]', sentence[found.end():])
                said.setdefault(sentence, (0 if full else 1 if opens else 2 if inner else 4, hit, sentence, full))
    if not said:
        raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)  # "TC-99" stands nowhere.
    best = min(rank for rank, *_ in said.values())
    if best >= 4 and places > _MANY and not re.search(r'\d', term):
        return None
    ranked = sorted(said.values(), key=lambda row: row[0])
    defined = [row for row in ranked if row[0] <= 2]
    rows = (defined[:3] if len(defined) <= 4 else None) if defined else [row for row in ranked if row[0] == best][:1 if best == 5 else 3]
    if not rows:
        return None
    # An abbreviation is explained by what it stands for and by the sentence that says what it is.
    full = next((full for *_, full in rows if full), '')
    parts, lines = _parts(scope), []
    for _, hit, sentence, _ in rows:
        place = min((part for part in parts if sentence in part.text.value and any(one is hit for one in part.section.hits)), key=lambda part: len(part.text.value), default=None)
        lines.append((f'“{_quoted(place.section.label)}”' if place else _where([hit]), sentence))
    if full:
        lead = f'“{term}” viết tắt của “{_quoted(full)}”.\n'
    elif rows[0][0] == 2 and (inner := re.match(r'\s*[:=]\s*([^;)]{3,160}?)[.]?\s*(?=[;)]|$)', rows[0][2][spelled.search(rows[0][2]).end():])):
        lead = f'“{term}” trong tài liệu là “{_quoted(inner[1])}”.\n'
    else:
        lead = '' if defined else f'Tài liệu không giải thích riêng “{term}”, chỉ nhắc tới như sau.\n'
    listed = f'Tài liệu viết ở {lines[0][0]}:\n{lines[0][1]}' if len(lines) == 1 else '\n'.join(
        ('' if at and lines[at - 1][0] == place else f'Ở {place}:\n') + sentence for at, (place, sentence) in enumerate(lines))
    return [(rows[0][1], lead + listed, [EvidenceQuote(hit, sentence) for _, hit, sentence, _ in rows])]
