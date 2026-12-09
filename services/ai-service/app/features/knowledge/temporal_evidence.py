"""Check explicit calendar/time bindings, in addition to numeric membership.

This is a typed-data guard, not a general semantic-entailment proof. Unparsed
natural-language dates still pass through the ordinary number/language checks.
"""
import re
import unicodedata
from datetime import date

DATE = re.compile(r'\b(?:\d{4}-\d{1,2}-\d{1,2}|\d{1,2}/\d{1,2}/\d{4})\b')
TIME = re.compile(r'\b([01]?\d|2[0-3]):([0-5]\d)\b')


def fold(value):
    return ''.join(c for c in unicodedata.normalize('NFD', value.casefold().replace('đ', 'd'))
                   if unicodedata.category(c) != 'Mn')


def canonical_date(raw):
    # Numeric identifier/UUID fragments are not dates. Validate the bounded
    # calendar shape before int/date conversion, which can otherwise overflow.
    if not DATE.fullmatch(raw):return None
    try:
        if '-' in raw:
            year, month, day = map(int, raw.split('-'))
        else:
            day, month, year = map(int, raw.split('/'))
        return date(year, month, day).isoformat()
    except ValueError:
        return None


def _role(prefix):
    prefix = re.split(r'[.!?;\n]', prefix)[-1]
    marks = [(m.start(),'START' if m.group() in {'bat dau','mo dang ky','tu'} else 'END')
        for m in re.finditer(r'\b(bat dau|mo dang ky|tu|ket thuc|han chot|han cuoi|han dang ky|han nop|han thanh toan|den|dong dang ky)\b',fold(prefix))]
    # Keep the accent here: currency "đồng" and the verb "đóng" both fold to
    # dong, but only the latter closes a registration interval.
    marks.extend((len(fold(prefix[:m.start()])),'END') for m in re.finditer(r'\bđóng\b',prefix,re.I))
    if not marks:
        return None
    return max(marks,key=lambda m:m[0])[1]


def bindings(text):
    result, previous_date = [], None
    for sentence in re.split(r'[.!?;\n]+', text):
        dates = [(m.start(), m.end(), canonical_date(m.group())) for m in DATE.finditer(sentence)]
        dates = [d for d in dates if d[2]]
        times = [(m.start(), m.end(), f'{int(m.group(1)):02}:{m.group(2)}') for m in TIME.finditer(sentence)]
        for start, end, value in dates:
            result.append((value, None, _role(sentence[max(0, start-70):start])))
        time_first = bool(dates and times and times[0][0] < dates[0][0])
        for start, end, value in times:
            options = [d for d in dates if d[0] > start] if time_first else [d for d in dates if d[1] <= start]
            selected = (options[0] if time_first else options[-1]) if options else None
            if selected is None and len(dates) == 1:
                selected = dates[0]
            current_date = selected[2] if selected else (previous_date if 'cung ngay' in fold(sentence) else None)
            result.append((current_date, value, _role(sentence[max(0, start-70):start])))
        if dates:
            previous_date = dates[-1][2]
    return result


def supported_temporals(answer, evidence):
    source = bindings(evidence)
    for day, clock, role in bindings(answer):
        # A lone time need not repeat a date; a lone date need not repeat a time.
        matching = [(d, t, r) for d, t, r in source
                    if (day is None or d == day) and (clock is None or t == clock)]
        if not matching:
            return False
        roles = {r for _, _, r in matching if r is not None}
        if role is not None and roles and role not in roles:
            return False
    return True


def expand_short_dates(answer, evidence):
    """Complete dd/mm only when a single source year matches; then validate its role normally."""
    dates = {canonical_date(match.group()) for match in DATE.finditer(evidence)} - {None}
    def expand(match):
        day, month = map(int, match.groups())
        candidates = [date.fromisoformat(value) for value in dates
                      if date.fromisoformat(value).day == day and date.fromisoformat(value).month == month]
        prefix = answer[max(0, match.start()-70):match.start()]
        if len(candidates) == 1 and re.search(r'\b(?:ngay|tu|den|vao)\s*$', fold(prefix)):
            return candidates[0].strftime('%d/%m/%Y')
        return match.group()
    return re.sub(r'(?<![\d/])(\d{1,2})/(\d{1,2})(?![/\d])', expand, answer)


def complete_calendar_sentences(answer, evidence):
    """Render an unambiguous source sentence when a generated calendar sentence
    omitted its clock precision. No second model call or invented date arithmetic.
    Explicitly wrong bindings must be rejected BEFORE this function is called.
    Multiple possible source sentences are left alone, never arbitrarily chosen.
    """
    source = list(dict.fromkeys(s.strip() for s in re.split(r'(?<=[.!?;])\s+|\n+', evidence)
                               if DATE.search(s) and TIME.search(s) and len(s) <= 700))
    result, seen = [], set()
    list_prefix = re.compile(r'^\s*(?:[-*+]|\d+[.)])\s+')
    for line in answer.split('\n'):
        completed = []
        for sentence in re.split(r'(?<=[.!?;])[ \t]+', line):
            dates = {canonical_date(m.group()) for m in DATE.finditer(sentence)}
            if dates and not TIME.search(sentence):
                matches = [s for s in source if dates <= {canonical_date(m.group()) for m in DATE.finditer(s)}]
                if len(matches) == 1:
                    prefix = list_prefix.match(sentence)
                    sentence = prefix.group() + list_prefix.sub('', matches[0]) if prefix else matches[0]
            if sentence not in seen:
                completed.append(sentence)
                seen.add(sentence)
        if completed:
            result.append(' '.join(completed))
    return '\n'.join(result)
