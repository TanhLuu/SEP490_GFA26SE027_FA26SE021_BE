"""The lines of the documents an answer rests on: enough of them for every idea it states, and none for ideas it does not.

An idea is recognised by words standing next to each other ("lưu 5 năm", "hen phế quản"), never by loose ones: two
sentences on different matters share plenty of single Vietnamese syllables. A document in another language shares no
words with the answer at all; there each sentence of the answer is matched by meaning.
"""
from collections import Counter
from dataclasses import dataclass
import math
import re

from app.features.assistant.assistant_grounding import words
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.listed_in_turn import as_written
from app.features.assistant.settled_cases import heading
from app.features.execution.output_validation import evidence_numbers

QUOTE_CHARS = 700
MAX_LINES = 12
_IDEA = 1.6  # What a further line has to add: about two telling words the lines so far do not show.
_PLAIN = frozenset('la va cua cac nhung cho trong voi theo mot co duoc khong khi thi nay do ve tu den hoac phai bi the o tren duoi gom bao '
                   'ra vao cung neu se da dang can nen de tai lieu quy dinh sau truoc moi nguoi ngay thang nam nhu nham boi con rang day'.split())
_ITEM = re.compile(r'\s*(?:[-•*+–]|\(?(?:\d{1,2}|[a-zđ]{1,2}|[ivx]{1,4})[.)])\s', re.I)
_RARE, _ASKED = 1.5, .8  # How much rarity among the lines read counts; a word of the question counts a little less.
_OWN_LINE = .65, .06  # Similarity from which a clause has a line of its own, and by how much it must beat those already shown.
_NEXT_ITEM = .55, .2  # The same for another item of a list one item of which is shown: "It does not send bills to insurers" for "gửi hóa đơn cho …".
_MAX_COMPARED = 48  # Lines of another language compared by meaning for one answer.


@dataclass(frozen=True)
class _Line:
    place: int  # Its position among all lines read.
    passage: int
    quote: EvidenceQuote
    words: tuple
    figures: frozenset
    titles: frozenset  # The words of the document's name and of the section it stands in.
    label: bool  # A heading: it names a matter and says nothing about it.


def lines(passage):
    """Exact slices of the stored passage, short enough to show as a citation."""
    for line in passage.text.splitlines():
        line = line.strip()
        if len(line) <= QUOTE_CHARS:
            yield line
            continue
        start = 0
        while start < len(line):
            end = len(line) if len(line) - start <= QUOTE_CHARS else (
                max((m.end() for m in re.finditer(r'[.;!?](?=\s)', line[start:start + QUOTE_CHARS])), default=0) + start)
            end = end if end > start else start + QUOTE_CHARS
            yield line[start:end].strip()
            start = end


def _unbroken(pieces, content):
    """A sentence printed over several lines is one line again, as long as the document has it so."""
    prose = sorted(len(line) for line in pieces if len(line) > 40 and ' | ' not in line)
    width = prose[int(.9 * (len(prose) - 1))] if len(prose) > 2 else 0
    # A text broken at a fixed width also breaks before a capital letter.
    fixed = 0 < width <= 100 and 2 * sum(line[-1] not in '.:;!?' for line in pieces if len(line) > 40 and ' | ' not in line) >= len(prose)
    found = []
    for line in pieces:
        last = found[-1] if found else ''
        whole, tail = f'{last}\n{line}', last.rsplit('\n', 1)[-1]
        if (last and line and last[-1] not in '.:;!?|' and ' | ' not in last and ' | ' not in line and not _ITEM.match(line)
                and (len(tail) > 40 and line[0].islower() or fixed and len(tail) >= .8 * width)
                and len(whole) <= QUOTE_CHARS and whole in content):
            found[-1] = whole
        else:
            found.append(line)
    return found


def _written(passages):
    found = []
    for index, passage in enumerate(passages, 1):
        path = heading(passage.hit)
        titles = frozenset(words(f"{path} {getattr(passage.hit, 'title', None) or ''}"))
        for line in _unbroken(list(lines(passage)), passage.hit.content):
            if line and (original := as_written(line, passage.hit.content)):
                label = bool(re.fullmatch(r'\W*[=#*]{2,}.*', line)) or tuple(words(line)) == tuple(words(path.split(' › ')[-1]))
                found.append(_Line(len(found), index, EvidenceQuote(passage.hit, original), tuple(words(line)),
                                   frozenset(evidence_numbers(line)), titles, label))
    return found


class _Answer:
    """The words of the answer in order, each with what it is worth as evidence."""

    def __init__(self, text, question, rows):
        self.words, self.figures, self.asked = words(text), evidence_numbers(text), set(words(question))
        different = {row.words for row in rows}
        count = max(2, len(different))
        holding = Counter(word for own in different for word in set(own))
        self.worth = [(.1 if word in _PLAIN else (math.log(1 + count / max(1, holding[word])) / math.log(1 + count)) ** _RARE)
                      * (_ASKED if word in self.asked else 1) for word in self.words]

    def shown(self, row, least=2):
        """Positions of the words this line shows, in runs of `least` words or more; an item the answer names whole counts as well."""
        pairs, runs, at = set(zip(row.words, row.words[1:])), [], 0
        while at < len(self.words):
            end = at
            while end + 1 < len(self.words) and (self.words[end], self.words[end + 1]) in pairs:
                end += 1
            if end > at:
                runs.append(range(at, end + 1))
            at = end + 1
        telling = {word for word in row.words if word not in _PLAIN and len(word) > 1}
        whole = telling <= {self.words[at] for run in runs for at in run}
        return frozenset(at for run in runs if whole or len(run) >= least or any(re.search(r'\d', self.words[i]) for i in run) for at in run), whole

    def value(self, places, titles=frozenset()):
        """What these words are worth; a long piece written word for word counts however common its words are."""
        longest = run = 0
        for at in sorted(places):
            run = run + 1 if at - 1 in places else 1
            longest = max(longest, run)
        return max(sum(self.worth[at] * (.3 if self.words[at] in titles else 1) for at in places), .3 * longest if longest > 5 else 0)


def _ranked(answer, source, question, rows):
    said, wanted = _Answer(answer, question, rows), set(words(answer))

    def closeness(row):
        own = set(row.words)
        return (said.value(said.shown(row)[0]) + 2 * len(row.figures & said.figures)
                + (len(own & wanted) + .4 * len(own & said.asked)) / math.sqrt(len(own) + 4) + (1.5 if row.passage == source else 0)
                - (2 if row.label else 0))
    return said, sorted(rows, key=lambda row: (-closeness(row), row.place))


def closest_line(answer, source, question, passages):
    """The one line nearest to the answer, None when no line of the passages can be shown."""
    rows = _written(passages)
    return _ranked(answer, source, question, rows)[1][0].quote if rows else None


def proof_quotes(answer, source, question, passages, needed=(), most=MAX_LINES):
    """The original lines carrying what the answer says, in the order of the documents.

    The passage the model named is preferred. needed: figures that must be shown wherever they stand (a calculation used them).
    """
    rows = _written(passages)
    if not rows:
        return ()
    said, order = _ranked(answer, source, question, rows)
    # The words of the first line's own title say what the whole answer is about; they call for no line of their own.
    chosen, titles = [order[0]], order[0].titles
    covered = set(said.shown(order[0])[0])
    shown = {row.place: said.shown(row, 3) for row in rows}

    def gain(row):
        places, whole = shown[row.place]
        fresh = places - covered
        return 0 if row.label else said.value(fresh, titles) * (2 if whole and len(fresh) > 1 else 1) + 1.5 * len(
            {number for number in row.figures & said.figures if any(said.words[at] in words(number) for at in fresh)})
    while len(chosen) < most:
        best = max(order, key=gain)  # Of equals, the closest to the whole answer.
        if gain(best) < _IDEA:
            break
        chosen.append(best)
        covered |= shown[best.place][0]
    for number in needed:
        if not any(number in row.figures for row in chosen) and (row := next((row for row in order if number in row.figures), None)):
            chosen.append(row)
    return _blocks({row.place for row in chosen}, rows)


def _blocks(places, rows):
    """One source for lines that follow each other, and for the items of a list together with the line that opens it."""
    places, by_place = set(places), {row.place: row for row in rows}

    def together(first, last):
        """The exact piece of the passage from one line to another, '' when it is too long to show."""
        content = by_place[first].quote.hit.content
        start = content.find(by_place[first].quote.quote)
        end = content.find(by_place[last].quote.quote, start)
        end = end + len(by_place[last].quote.quote) if end >= 0 else -1
        return content[start:end] if 0 <= start < end and end - start <= QUOTE_CHARS else ''

    def follows(place):
        """The next line is an item of the same list."""
        after = by_place.get(place + 1)
        return after is not None and after.passage == by_place[place].passage and _ITEM.match(after.quote.quote) is not None
    for place in sorted(places):
        row = by_place[place]
        if row.quote.quote.endswith(':') and not places & {place + 1, place + 2, place + 3}:
            # "Tiêu chuẩn nhập viện:" says nothing without the list below it.
            last = place
            while by_place.get(last + 1) and by_place[last + 1].passage == row.passage and (last == place or follows(last)) and together(place, last + 1):
                last += 1
            places |= set(range(place, last + 1))
        elif _ITEM.match(row.quote.quote):
            first = place
            while (first - 1 in by_place and by_place[first - 1].passage == row.passage and not by_place[first].quote.quote.endswith(':')
                   and (first == place or _ITEM.match(by_place[first].quote.quote))):
                first -= 1
            block = set(range(first, place + 1))
            if by_place[first].quote.quote.endswith(':') and together(first, place) and 2 * len(block & places) >= len(block) - 1:
                places |= block
    found, run = [], []
    for place in sorted(places):
        if run and place == run[-1] + 1 and by_place[place].passage == by_place[run[0]].passage and together(run[0], place):
            run.append(place)
            continue
        if run:
            found.append(run)
        run = [place]
    if run:
        found.append(run)
    quotes = [EvidenceQuote(by_place[run[0]].quote.hit, together(run[0], run[-1]) or by_place[run[0]].quote.quote) for run in found]
    return tuple({(quote.hit.chunk_id, quote.quote): quote for quote in quotes}.values())


def _names(text):
    """Names, codes and figures: what a translation keeps as it is."""
    return {token for token in re.findall(r'[A-Za-z0-9][\w&/-]*', text) if len(token) > 1 and re.search(r'[A-Z]|\d', token)} | evidence_numbers(text)


def _states(row):
    """It says something: "No smoking inside the units." does, a cell ("PE Policy Engine") or the head of a page does not."""
    text, size = row.quote.quote, len(row.words)
    return size > 8 or size > 5 and (' | ' in text or _ITEM.match(text) is not None) or size > 3 and text[-1] in '.;!?'


def _clauses(idea):
    """The statements joined in one sentence. In a short one "ứng dụng web và ứng dụng di động" are two names, not two statements."""
    least = 2 if idea.count(',') > 1 or len(words(idea)) > 24 else 7
    parts = [part.strip(' .;') for part in re.split(r'[,;:]\s+|\s+(?:và|hoặc)\s+', idea)]
    return [part for part in parts if len(words(part)) > least] if len(parts) > 1 else []


async def translated_quotes(answer, source, question, passages, embed, most=MAX_LINES):
    """The same for passages in another language. embed: texts to vectors, None when it cannot."""
    from app.features.execution.embeddings import cosine
    rows = _written(passages)
    if not rows:
        return ()
    _, order = _ranked(answer, source, question, rows)
    pool = [row for row in order if not row.label and len(row.words) > 1][:_MAX_COMPARED] or order[:1]
    ideas = [part.strip() for part in re.split(r'(?<=[.;!?])\s+|\n+', answer) if len(words(part)) > 2][:MAX_LINES] or [answer]
    clauses = [clause for idea in ideas for clause in _clauses(idea)][:MAX_LINES]
    # A bullet says nothing, but in a short line it moves the meaning by a tenth, either way: such a line is compared with and without it.
    bare = {i: row.quote.quote[mark.end():] for i, row in enumerate(pool) if len(row.words) <= 12 and (mark := _ITEM.match(row.quote.quote))}
    vectors = await embed([*ideas, *clauses, *(row.quote.quote for row in pool), *bare.values()]) if len(pool) > 1 else None
    if vectors is None:
        return _blocks({order[0].place}, rows)
    size = len(ideas) + len(clauses)
    said, held = vectors[:size], [[vector] for vector in vectors[size:size + len(pool)]]
    for i, vector in zip(bare, vectors[size + len(pool):]):
        held[i].append(vector)
    kept = [_names(row.quote.quote) for row in pool]
    # A name half of the lines carry ("AI") tells none of them apart.
    common = {name for name, held_by in Counter(name for names in kept for name in names).items() if held_by > max(2, len(pool) / 8)}
    known = _names(question) | {name for row in rows for name in _names(f"{heading(row.quote.hit)} {getattr(row.quote.hit, 'title', None) or ''}")}

    def nearest(at, text, among):
        wanted = _names(text)
        return max((max(cosine(said[at], vector) for vector in held[i]) + .1 * min(3, len(wanted & kept[i] - known - common)) + .03 * min(2, len(wanted & kept[i] & known))
                    + (.05 if pool[i].passage == source else 0), -i) for i in among)
    telling = [i for i in range(len(pool)) if _states(pool[i])]
    chosen = []
    for at, idea in enumerate(ideas):
        chosen.append(-nearest(at, idea, range(len(pool)))[1])
        # "Gói Family và Plus": what the first line does not name is in another one.
        for name in sorted(_names(idea) - known - set().union(*(kept[i] for i in chosen))):
            if among := [i for i in range(len(pool)) if name in kept[i]]:
                chosen.append(-nearest(at, idea, [i for i in among if i in telling] or among)[1])
    items = {i for i in telling if _ITEM.match(pool[i].quote.quote)}
    for at, clause in enumerate(clauses if telling else (), len(ideas)):
        score, best = nearest(at, clause, telling)
        ahead, best = score - nearest(at, clause, chosen)[0], -best
        same_list = best in items and any(i in items and pool[i].passage == pool[best].passage for i in chosen)
        if any(score >= least and ahead >= gap for least, gap in (_OWN_LINE, *((_NEXT_ITEM,) if same_list else ()))):
            chosen.append(best)
    return _blocks({pool[i].place for i in list(dict.fromkeys(chosen))[:most]}, rows)
