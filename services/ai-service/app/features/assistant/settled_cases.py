"""A rule that goes by amounts: which of its cases applies to the question, and what that case comes to.

"Vốn 23 tỷ nộp trễ 55 ngày thì phạt bao nhiêu tiền" takes one row of two tables and a percentage. A small model mixes up
neighbouring cases and writes another formula each time, so the server picks the case, hides the others and does the sum.
A case is a table row ("Số ngày trễ: 8 đến 37 | Mức phạt: 3%") or part of a sentence ("chậm từ 8 đến 37 ngày phạt 3%, …").
"""
from dataclasses import dataclass, replace
from decimal import Decimal
import itertools
import re

from app.core.vietnamese_policy import fold, mostly_vietnamese
from app.features.assistant.amount_ranges import UNIT_WORDS, columns, priced_per, range_rows, scale, stretch_spans, sum_to_pay
from app.features.assistant.assistant_dialogue import has_accents, spelled, typed
from app.features.assistant.assistant_grounding import words
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.listed_in_turn import SENTENCE, as_written
from app.features.assistant.question_reasoning import COMMON_WORDS, MONEY, asks_verdict, figure, limits, quantities, states_denial, verdict_word, written
from app.features.execution.output_validation import evidence_numbers

_MAX_CASE_CHARS = 320
_PART = re.compile(r'(?<=[;,:])\s+|\s+(?=(?:và|còn|and)\s+(?:[^\W\d]+\s+){0,4}?(?:từ|trên|dưới|quá|hơn|ít nhất|tối thiểu|tối đa|không quá|chưa đến'
                   r'|from|over|above|under|below|up to)\s+\d)')

_ITEM = re.compile(r'(?:[-•+*]|\w{1,2}[.)])\s')
_IN_TURN = re.compile(r'\b(?:lần lượt|tương ứng|respectively)\b', re.I)


@dataclass(frozen=True)
class Settled:
    """The cases that the amounts of a question lead to."""
    hint: str
    passages: tuple  # Without the other cases of the same rules.
    rows: dict  # {(passage number, case): [(amount, unit), ...]}
    hidden: frozenset  # The other cases.


def heading(hit):
    first, newline, _ = hit.content.partition('\n')
    return first.strip('[] ') if newline and first.startswith('[') and first.endswith(']') else (hit.title or '')


def table_rows(passages):
    return [(index, line.strip()) for index, passage in enumerate(passages, 1)
            for line in passage.text.splitlines() if ' | ' in line and ': ' in line]


def _slices(pattern, text):
    start = 0
    for match in [*pattern.finditer(text), None]:
        yield text[start:match.start() if match else len(text)]
        start = match.end() if match else start


def _tidy(piece):
    return re.sub(r'^(?:[-•+*]|[a-zđ]\)|(?:và|còn|and)\b)\s*|[\s,;]+$', '', piece.strip())


def _pieces(question, line):
    """The line with each case of a rule on its own: (piece, is it a case, is it a sentence that may belong to another rule).

    All pieces are exact slices of the line.
    """
    if ' | ' in line or not stretch_spans(question, line):
        return [(line.strip(), False, False)]
    found = []
    for sentence in _slices(SENTENCE, line):
        parts = list(_slices(_PART, sentence))
        spans = [stretch_spans(question, part) for part in parts]
        unit = max((unit for span in spans for unit in span), key=lambda unit: sum(unit in span for span in spans), default=None)
        stating = [index for index, span in enumerate(spans) if unit in span]
        if len(stating) < 2 or _IN_TURN.search(sentence):
            found.append((_tidy(sentence), len(stating) == 1, not _ITEM.match(sentence.strip())))
            continue
        opening = max((index + 1 for index in range(stating[0]) if parts[index].endswith(':')), default=0)
        starts = [opening, *(index + 1 for index, part in enumerate(parts[:-1]) if index >= opening and part.endswith(';'))]
        if any(sum(start <= index < stop for index in stating) != 1 for start, stop in zip(starts, [*starts[1:], len(parts)])):
            # "Phạt 3%, khi chậm từ 8 đến 37 ngày, phạt 5%, khi …": what belongs to which case is not clear.
            if quantities(' '.join(parts[opening:stating[0]])):
                return [(line.strip(), False, False)]
            starts = stating
        place, cuts = 0, []
        for part in parts:
            cuts.append(sentence.index(part, place))
            place = cuts[-1] + len(part)
        cuts = [cuts[start] for start in starts]
        if stretch_spans(question, _tidy(sentence[cuts[1]:]))[unit][0] == 0:
            cuts[0] += stretch_spans(question, sentence[cuts[0]:cuts[1]])[unit][0]  # "Nộp chậm từ 1 đến 10 ngày phạt 2%, từ 11 đến 35 ngày phạt 8%".
        found.append((_tidy(sentence[:cuts[0]]), False, False))
        found += [(_tidy(sentence[start:stop]), True, False) for start, stop in zip(cuts, [*cuts[1:], len(sentence)])]
    return [piece for piece in found if piece[0]]


def introduction(passage, case, cases=()):
    """What stands above the case: the heading of the passage and the last line before its table, or the last two sentences before its list."""
    before = [text.strip() for text in passage.text.partition(case)[0].splitlines() if text.strip()]
    if ' | ' in case:
        return ' '.join((heading(passage.hit), *[text for text in before if ' | ' not in text and text not in cases][-1:]))
    while before and before[-1] in cases:
        before.pop()
    return ' '.join((heading(passage.hit), *itertools.takewhile(lambda text: ' | ' not in text and text not in cases, before[:-3:-1])))


def settle(question, passages):
    """The cases of the question, or None. A follow-up asks about its own amounts ("còn 40 ngày thì sao") and the subject before."""
    first = question.split('\n')[0]
    asked = first if quantities(first) else question
    if not quantities(asked):
        return None
    opened, cases = [], set()
    for index, passage in enumerate(passages, 1):
        pieces = [piece for line in passage.text.splitlines() for piece in _pieces(asked, line)]
        spread, groups = replace(passage, text='\n'.join(text for text, _, _ in pieces)), {}
        stating = {text: loose for text, case, loose in pieces if case and len(text) <= _MAX_CASE_CHARS}
        for text in stating:
            groups.setdefault(introduction(spread, text, stating), []).append(text)
        kept = {text for above, group in groups.items() for run in [scale(asked, group, above)] if len(run) > 1 for text in run
                if not stating[text] or any(_meaning(text, typed) & _meaning(other, typed) for other in run if other != text)}
        cases |= {(index, text) for text in kept}
        opened.append(spread if kept else passage)
    rows = table_rows(passages)
    rows = [*(rows if len(rows) > 1 else ()), *sorted(cases)]
    told = {text for _, text in cases}
    rule = lambda row: (introduction(opened[row[0] - 1], row[1], told), columns(row[1]))
    settled, beaten = range_rows(asked, rows, lambda row: rule(row)[0], question)
    settled = _on_subject(question, passages, {row: (f'{rule(row)[0]} {row[1]}', amounts) for row, amounts in settled.items()})
    if not settled or any(len(line) > _MAX_CASE_CHARS for _, line in settled):
        return None
    # A pointer alone does not keep the model from copying a figure of the case next to it, or of the rule that was not asked about.
    shown, rules = {line for _, line in settled}, {rule(row) for row in (*settled, *beaten)}
    hidden = frozenset(line for index, line in rows if line not in shown and rule((index, line)) in rules)
    split = {index for index, line in cases if line in shown | hidden}
    return Settled('\n\nĐã so sánh số, trường hợp được hỏi ' + ('là: ' if any(line in told for line in shown) else 'thuộc dòng bảng: ')
                   + '; '.join(f'{line} (đoạn [{index}])' for index, line in settled),
                   tuple(without_lines(opened[index - 1] if index in split else passage, hidden) for index, passage in enumerate(passages, 1)),
                   settled, hidden)


def _on_subject(question, passages, settled):
    """"Đoàn 40 người được giảm bao nhiêu" is no question about companies of 21 to 80 people.

    A rule that shares at most one word with the question is left out when the passages without a settled case share more with it.
    settled: {row: (the text of its rule, amounts)}.
    """
    split = spelled(question)
    subject, texts = _meaning(question, split), [_meaning(f'{heading(passage.hit)} {passage.text}', split) for passage in passages]
    shared = {row: subject & _meaning(text, split) for row, (text, _) in settled.items()}
    weigh = lambda found: sum(1 / max(1, sum(word in own for own in texts)) for word in found)  # "Ngày làm việc" is in many passages.
    holding = {index for index, _ in settled}
    rival = max((weigh(subject & own) for index, own in enumerate(texts, 1) if index not in holding), default=0)
    return {row: amounts for row, (_, amounts) in settled.items() if len(shared[row]) > 1
            or (weigh(shared[row]) >= rival if shared[row] else not rival and not any(shared.values()))}


def without_lines(passage, hidden):
    return replace(passage, text='\n'.join(line for line in passage.text.splitlines() if line.strip() not in hidden))


# ---- what a case comes to ----
# Limits and steps change what a case comes to; so does a reduction, when another sentence grants it.
_LIMITED = (r'tối đa|tối thiểu|không quá|không vượt|ít nhất|giới hạn|trong vòng|cộng thêm|tính thêm|đầu tiên|lũy tiến|at most|at least|minimum|maximum|first|up to')
_ADJUSTS, _LIMITED = re.compile(rf'\b(?:{_LIMITED}|miễn|giảm|trừ|free|discount)\b|\d+ (?:giờ|ngày|tháng|người|kg) đầu\b', re.I), re.compile(rf'\b(?:{_LIMITED})\b', re.I)
_PRICE = re.compile(r'(\d+(?:[.,]\d+)*)\s*([^\W\d_]+(?: đồng)?)\s*((?:/|mỗi |một |per ).*)?')
_SHARE = re.compile(r'(\d+(?:[.,]\d+)?)\s*%\s*((?:/|mỗi |một |per ).*)?')
_VALUE = re.compile(r'((?:[^\W\d_]+\s+){0,2})(\d+(?:[.,]\d+)*\s*(?:%|[^\W\d_]+(?: đồng)?)(?:\s*(?:/|mỗi |một )\s*[^\W\d_]+)?)')
_FEE = re.compile(r'\b(?:hoi phi|le phi|hoc phi|(?:phi|cuoc|gia|tien) (?!(?:cho|cua|theo|la|phai|moi|mot|hang)\b)[a-z]+(?: [a-z]+)?)\b')


# What happens to someone, in the different words of a question and a rule.
_ACTS = tuple((re.compile(rf'\b(?:{accented})\b', re.I), re.compile(rf'\b(?:{fold(accented)}|{english})\b')) for accented, english in (
    ('trễ|chậm|muộn|quá hạn', 'late|overdue|delay(?:ed)?'), ('hoàn|trả lại|nhận lại|lấy lại', 'refund(?:ed)?'), ('phạt', 'penalty|fined?'),
    ('hủy|huỷ|rút', 'cancel\\w*'), ('giảm|ưu đãi|chiết khấu', 'discount|reduc\\w+'), ('gia hạn', 'renew\\w*|exten\\w+'), ('thưởng|tặng', 'bonus|reward')))
_CLOSING = re.compile(r'(?:\bcó\b(?=.*\bkhông\b)|\b(?:đúng|phải)?\s*(?:không|chưa)\b(?: (?:ạ|vậy|nhỉ|thế))?\s*[?.!]*\s*$)', re.I)
_EMPTY = frozenset((*COMMON_WORDS, *UNIT_WORDS, *('công ty doanh nghiệp đơn vị hội viên cơ sở đồng nghìn triệu tỷ nhân viên người mức số lên xuống trở đúng hết hiện đạt'.split())))


def _meaning(text, split):
    """The words that carry the meaning, written as the question writes them, with one name for "trễ", "chậm" and "muộn"."""
    accents = split is typed
    text = re.sub(r'\b(?:ngày|giờ|ngay|gio) (?:làm việc|lam viec)\b', ' ', text if accents else fold(text), flags=re.I)  # A unit, not a subject.
    for number, (accented, folded) in enumerate(_ACTS):
        text = (accented if accents else folded).sub(f' act{number}x ', text)
    empty = {form for word in _EMPTY for form in split(word) if len(form) > 1}  # "Xếp loại A".
    return {word for word in split(text) if not word.isdigit()} - empty


def _condition_and_outcome(case, unit):
    """("Số ngày trễ: 8 đến 37 Mức phạt", "3%"), ("chậm từ 8 đến 37 ngày", " phạt 3%"). unit: what the rule goes by."""
    if ' | ' in case:
        cells = [cell.partition(': ') for cell in case.split(' | ')]
        return ' '.join((cells[0][0], cells[0][2], *(name for name, _, _ in cells[1:]))), ' '.join(value for _, _, value in cells[1:])
    start, end = stretch_spans(f'1 {unit}', case).get(unit, (0, 0))
    if re.search(r'\w', case[end:]):
        return case[:end], case[end:]
    outcome = re.split(r'\b(?:nếu|khi|với|đối với|cho|if|when|for)\b', case[:start])[0]  # "Phạt 3% nếu chậm từ 8 đến 37 ngày".
    return case[len(outcome):end], outcome


def stated_values(case, unit):
    """(what, figure) that follow from a case: ("Mức phạt", "3%") in a row, ("phạt", "3%") in a sentence."""
    if ' | ' in case:
        return [(name, value.strip()) for name, _, value in (cell.partition(': ') for cell in case.split(' | ')[1:])]
    return [(re.sub(r'\s*\b(?:là|bằng)\s*$|\s+$', '', name), value) for name, value in _VALUE.findall(_condition_and_outcome(case, unit)[1])]


def case_wording(case):
    """"Số vé: 11 vé (Quy mô: Trên 50 nhân viên)."."""
    if ' | ' not in case:
        return f"{case[:1].upper()}{case[1:].rstrip('.')}."
    label, *cells = case.split(' | ')
    return f"{'; '.join(cells)} ({label})."


def _adjusted(settled):
    """Something changes or limits the figures of a case, or it is not in Vietnamese: the model has to read it."""
    told = {line for _, line in settled.rows}
    for (index, line), ((_, unit), *_) in settled.rows.items():
        if not mostly_vietnamese(line) or _LIMITED.search(_condition_and_outcome(line, unit)[1]):
            return True
        passage = settled.passages[index - 1]
        above, about = introduction(passage, line), _meaning(f'{heading(passage.hit)} {line}', typed)
        for sentence in (sentence for text in passage.text.splitlines() if ' | ' not in text and text.strip() not in told for sentence in _slices(SENTENCE, text)):
            # "Mức giảm giá vé" above a table names its subject; "được giảm 50%" elsewhere changes the fee.
            if (_LIMITED if sentence.strip() in above else _ADJUSTS).search(sentence) and _meaning(sentence, typed) & about:
                return True
    return False


def _cited(settled, index, line):
    content = settled.passages[index - 1].hit.content
    return EvidenceQuote(settled.passages[index - 1].hit, as_written(line, content) or line)


def settled_total(question, settled):
    """What the cases come to: 3 hours at "900.000 đồng/giờ", or 8% of a fee that the question or another case gives.

    Returns (text, quotes), None when the text leaves a doubt.
    """
    if _adjusted(settled) or re.search(r'\b(?:đơn giá|mỗi|từng|don gia|moi)\b|/', question, re.I):
        return None
    values = [(row, name, value) for row, ((_, unit), *_) in settled.rows.items() for name, value in stated_values(row[1], unit)]
    shares = [(row, name, match) for row, name, value in values if (match := _SHARE.fullmatch(value))]
    prices = [(row, name, match) for row, name, value in values if '%' not in value and (match := _PRICE.fullmatch(value))]
    shown = lambda value: written(value if isinstance(value, Decimal) else Decimal(str(value)))
    quotes = tuple(_cited(settled, index, line) for index, line in settled.rows)
    counted = lambda row, name, match: next(((amount, unit) for amount, unit in settled.rows[row] if amount is not None
                                             and priced_per(unit, f'{name} {match.group()}')), None)
    if len(settled.rows) == 1 and len(prices) == 1 and not shares and len(quantities(question)) == 1:
        row, name, price = prices[0]
        count = counted(row, name, price)
        return count and (f'Tổng cộng cho {shown(count[0])} {count[1]}: {shown(figure(price[1]) * Decimal(str(count[0])))} {price[2]} '
                          f'(cách tính: {price[1]} × {shown(count[0])}).', quotes)
    if len(shares) != 1:
        return None
    (row, name, share), paid = shares[0], sum_to_pay(question)
    above = lambda row: introduction(settled.passages[row[0] - 1], row[1])
    others = [(other, label, price) for other, label, price in prices if other != row and price[2].split()[0].casefold() in MONEY]
    if paid and not others:
        base, unit, what = Decimal(str(paid[0])), 'đồng', paid[1]
    elif not paid and len(others) == 1 and len(settled.rows) == 2:
        other, label, price = others[0]
        base, unit = figure(price[1]), price[2]
        what = next((match.group() for text in (label, above(other)) if (match := _FEE.search(' '.join(words(text))))), '')
    else:
        return None
    # A share of the membership fee is no share of the ticket price: the rule itself has to name what is paid.
    if not what or f' {what} ' not in f" {' '.join(words(f'{above(row)} {row[1]}'))} ":
        return None
    count = counted(row, name, share)
    total = base * figure(share[1]) / 100 * (Decimal(str(count[0])) if count else 1)
    times = f' × {shown(count[0])} {count[1]}' if count else ''
    return (f"{name[:1].upper()}{name[1:]} {share.group().strip()} của {shown(base)} {unit}{times} là {shown(total)} {unit}. "
            + ' '.join(case_wording(line) for _, line in settled.rows)), quotes


def settled_verdict(question, settled):
    """"Vốn 6 tỷ đóng 7.000.000 đồng phải không", "36 điểm xếp loại C đúng không": the server compares the claim with the case.

    Returns (text, quotes) or None.
    """
    if len(settled.rows) != 1 or _adjusted(settled):
        return None
    ((index, line), amounts), = settled.rows.items()
    claimed = quantities(question)
    for amount, _ in amounts:
        own = next((item for item in claimed if amount is not None and float(item[0]) == amount), None)
        if own is None:
            return None
        claimed.remove(own)
    same = _same_figure(question, line, amounts, claimed)
    if same is None:
        same = _same_outcome(question, settled, index, line, amounts)
    if same is None or not same and claimed and re.search(r'\bđược\b', question) and verdict_word(question, 'CO') == 'Có':
        return None  # "Có được 2 vé không" where five are allowed.
    return f"{verdict_word(question, 'CO' if same else 'KHONG')}. Theo tài liệu: {case_wording(line)}", (_cited(settled, index, line),)


def _same_figure(question, line, amounts, claimed):
    in_full = lambda found: [(value * MONEY[unit], 'đồng') if unit in MONEY else (value, unit) for value, unit in found]
    claimed, values = in_full(claimed), stated_values(line, amounts[0][1])
    stated = [value for value, unit in in_full(quantities('\n'.join(f'{name} {value}' for name, value in values))) if claimed and unit == claimed[0][1]]
    # "Trên 2%" is no figure to compare, nor is a price per hour with the total of three hours.
    if (states_denial(question) or len(claimed) != 1 or len(stated) != 1 or list(limits(question))
            or any(priced_per(unit, f'{name} {value}') for _, unit in amounts for name, value in values)):
        return None
    return stated[0] == claimed[0][0]


def _same_outcome(question, settled, index, line, amounts):
    """Does the case that applies end the way the question says (True), or only another case of the rule (False)? None when no case does."""
    split, claim = spelled(question), _CLOSING.sub(' ', question)
    for amount, _ in amounts:
        claim = re.sub(r'\d+(?:[.,]\d+)*', lambda match: ' ' if float(figure(match.group()) or 0) == amount else match.group(), claim, count=1)
    denied = lambda text: bool(re.search(r'\b(?:không|chưa|miễn|khong|chua|mien)\b', text, re.I))
    unit = amounts[0][1]
    condition, _ = _condition_and_outcome(line, unit)
    condition = f'{introduction(settled.passages[index - 1], line)} {condition}'
    outcomes = {case: _condition_and_outcome(case, unit)[1] for case in (line, *settled.hidden)}
    told, figures = _meaning(claim, split), evidence_numbers(claim)
    agreeing = {case for case, text in outcomes.items() if text.strip() and told - _meaning(condition, split) <= _meaning(text, split)
                and figures <= evidence_numbers(text) and denied(claim) == denied(text)}
    if line not in agreeing:
        return False if agreeing else None
    # Something said must be in the case itself, and nothing that only another case says.
    others = {word for case, text in outcomes.items() if case != line for word in split(text)} - set(split(f'{condition} {outcomes[line]}'))
    return True if (figures or told & _meaning(outcomes[line], split)) and not others & set(split(claim)) else None


_OUTSIDE = re.compile(r'\b(?:không|chưa) (?:khớp|đủ|thuộc|nằm|phù hợp|đạt|đáp ứng|được|có|bị|phải)\b|\bngoài (?:phạm vi|khoảng|mức)\b', re.I)


def misread(case, unit, text):
    """"67 nhân viên không khớp với quy mô trên 50": the model found the case, but draws the wrong conclusion from it."""
    value = ' '.join(value for _, value in stated_values(case, unit)) or _condition_and_outcome(case, unit)[1]
    figures, said = evidence_numbers(value), set(words(text))
    stated = figures & evidence_numbers(text) if figures else 2 * len(said & set(words(value))) >= len(set(words(value)))
    return not stated or bool(_OUTSIDE.search(text)) and not _OUTSIDE.search(case)


def only_case(question, settled):
    """(the case, its unit, what stands above it) for a plain question about one amount ("trễ 25 ngày phạt bao nhiêu"), None for any other."""
    if not settled or len(settled.rows) != 1 or asks_verdict(question) or len(quantities(question.split('\n')[0])) != 1:
        return None
    ((index, case), ((_, unit), *_)), = settled.rows.items()
    return case, unit, introduction(settled.passages[index - 1], case)


_ASKS_OUTCOME = re.compile(r'\b(?:bao nhieu|may|the nao|sao)\b')
_ASKS_ELSE = re.compile(r'\b(?:ai|dau|bao gio|bao lau|vi sao|tai sao|(?:khi|luc|ngay|thang|nam) nao)\b')
_ASKS_WHICH = re.compile(r'(\w+) (?:gi|(?<!the )nao)\b')  # "Xếp loại gì".


def asks_outcome(question, rule):
    """Does the question ask what this rule states? "Vốn 5 tỷ nộp trễ phạt bao nhiêu" does not ask for the fee of 5 tỷ."""
    asked, stated = fold(question.split('\n')[0]), fold(rule)
    which = _ASKS_WHICH.findall(asked)
    return bool(which or _ASKS_OUTCOME.search(asked)) and not _ASKS_ELSE.search(asked) and set(which) <= set(words(rule)) and all(
        plain.search(stated) for accented, plain in _ACTS if (accented if has_accents(question) else plain).search(question if has_accents(question) else asked))
