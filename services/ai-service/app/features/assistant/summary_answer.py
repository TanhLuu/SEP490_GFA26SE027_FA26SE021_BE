"""The answer to "tóm tắt tài liệu này": which documents, how much of each in the time that is left, and the lines every
point rests on.

One document gets an opening, its main points and what to watch out for. Several share the same space and the same time,
so each gets fewer points; every one of them is always there.
"""
from dataclasses import replace
import asyncio
import re

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.assistant_grounding import words
from app.features.assistant.assistant_progress import report_progress, seconds_left
from app.features.assistant.document_evidence import EvidenceQuote, cited_excerpt
from app.features.assistant.document_reading import document_hits, titled_documents, overview_request, retrieval_request, section_evidence, verify_hits
from app.features.assistant.document_sections import section_request
from app.features.assistant.document_summary import Writer, outline, summarize_document
from app.features.assistant.settled_cases import heading
from app.features.execution.output_validation import evidence_numbers
from app.features.execution.schemas import ContextCitation, DocumentReadCoverage, ExecutionResult
from app.features.knowledge.postgres_context_retriever import PostgresContextRetriever

_QUOTE_CHARS = 700
_MAX_DOCUMENTS = 16
_CALL_SECONDS = 5  # One reading call, with its second try when it needs one, on the machine that serves the model.
_LONGEST_SECONDS = 110  # Nobody waits longer than this for a summary, however long the documents are.
_SPARE_SECONDS = 20  # Left for checking the sources again and for storing the answer.
_POINTS = {1: 8, 2: 5, 3: 4, 4: 3, 5: 3}
# Company refuses an answer that reports more than this.
_MAX_CHUNKS, _MAX_CALLS = 100, 24


async def _requested(grounded, command, question, forced):
    """(the hits of each document to summarise, whether it is one section of them, whether these are all documents); None when the
    question is about a topic. Without `forced` a section is left to the reader that shows what the document writes there."""
    base = PostgresContextRetriever(grounded.execution.database, grounded.settings).statement(
        retrieval_request(command, 1), match_only=False).order_by(None).limit(None)
    lookup = None if overview_request(question) else section_request(question)
    if lookup and not lookup.contact:
        if not forced:
            return None
        hits = await section_evidence(grounded, base, lookup)
        return (_by_document(hits, command), True, False) if hits else None
    hits = await document_hits(grounded.execution.database, base)
    # "Tóm tắt biên bản này" with three documents selected is about the one that is a "Biên bản".
    chosen = titled_documents(question, {hit.document_id: hit.title for hit in hits})
    if chosen or not overview_request(question):
        hits = tuple(hit for hit in hits if hit.document_id in chosen)
    return (_by_document(hits, command), False, not chosen) if hits else None


def _by_document(hits, command):
    order = {identity: index for index, identity in enumerate(command.association_document_ids or ())}
    groups = {}
    for hit in sorted(hits, key=lambda hit: (order.get(hit.external_document_id, len(order)), str(hit.document_id), hit.chunk_index)):
        groups.setdefault(hit.document_id, []).append(hit)
    return list(groups.values())


def _section_name(hits):
    """The heading all of them stand under, as the document writes it."""
    paths = [heading(hit).split(' › ') for hit in hits]
    common = [names[0] for names in zip(*paths) if len(set(names)) == 1]
    return common[-1].replace('“', '').replace('”', '').replace('*', '')[:90] if len(common) > 1 or common and common[0] != (hits[0].title or '').strip() else ''


# ---- the text ----
def _title(name, section):
    name = (name or 'Tài liệu').replace('“', '').replace('”', '').replace('*', '')
    name = name if len(name) <= 76 else name[:75].rstrip() + '…'
    return f'**Tóm tắt “{section}” trong “{name}”**' if section else f'**Tóm tắt “{name}”**'


def _bullet(label, statements):
    text = ' '.join(statement.text for statement in statements)
    return f'- **{label}**: {text}' if label else f'- {text}'


def fitted(summary, room, together, section=''):
    """[(paragraph, its statements in the order they deserve a source)], at most `room` characters.

    The last sentence of the longest point goes first, then a caution; a point itself only when nothing else is left.
    """
    points, cautions = [(point.label, list(point.statements)) for point in summary.points], list(summary.cautions)
    about = summary.about
    while True:
        blocks = [(_title(summary.title, section), ())]
        if about:
            blocks.append((about.text if together else f'**Tài liệu này nói về gì?**\n{about.text}', (about,)))
        if points:
            listed = '\n'.join(_bullet(label, statements) for label, statements in points)
            blocks.append((listed if together or section else f'**Các ý chính**\n{listed}', tuple(statements[i] for i in range(4) for _, statements in points if i < len(statements))))
        if cautions:
            listed = '\n'.join(f'- {statement.text}' for statement in cautions)
            blocks.append((listed if together else f'**Cần lưu ý**\n{listed}', tuple(cautions)))
        size = sum(len(text) + 2 for text, _ in blocks)
        if size <= room:
            break
        if together and about and len(about.text) > 240 and len(sentences := re.split(r'(?<=[.!?])\s+', about.text)) > 1:
            about = replace(about, text=' '.join(sentences[:-1]))  # With little room the points tell more than a long opening.
            continue
        longest = max((statements for _, statements in points if len(statements) > 1), key=lambda statements: sum(len(s.text) for s in statements), default=None)
        if longest:
            longest.pop()
        elif len(cautions) > 1 or cautions and len(points) < 3:
            cautions.pop()
        elif len(points) > 1:
            points.pop(max(range(len(points)), key=lambda i: len(points[i][1][0].text)))
        elif points and about:
            points = []
        else:
            break
    if together:  # One paragraph for one document: the app shows the sources of a paragraph right below it.
        return [('\n'.join(text for text, _ in blocks), tuple(statement for _, statements in blocks[2:] + blocks[1:2] for statement in statements))]
    return blocks


# ---- the sources ----
def _slice(rows, text, said=''):
    """What the document writes in these lines, as one exact piece of it short enough to show. said: the sentence it has to contain."""
    content, start, end = rows[0].hit.content, None, 0
    for row in rows:
        at = content.find(row.source, end)
        if at < 0:
            continue
        if start is not None and at + len(row.source) - start > _QUOTE_CHARS:
            break
        start, end = at if start is None else start, at + len(row.source)
    if start is None:
        return ''
    if end - start <= _QUOTE_CHARS:
        return content[start:end]
    # One long line: the run of its sentences that has the most in common with the text.
    line, wanted, figures = content[start:end], set(words(text)), evidence_numbers(text)
    marks = [0, *(match.end() for match in re.finditer(r'[.!?;](?=\s)', line)), len(line)]
    best = (-1.0, 0, _QUOTE_CHARS)
    for index, first in enumerate(marks[:-1]):
        last = max((mark for mark in marks[index + 1:] if mark - first <= _QUOTE_CHARS), default=min(len(line), first + _QUOTE_CHARS))
        piece = line[first:last]
        if said and said in line and said not in piece:
            continue
        best = max(best, (len(wanted & set(words(piece))) + 3 * len(figures & evidence_numbers(piece)) - .001 * first, first, last))
    return line[best[1]:best[2]].strip()


def _quotes(statement, order):
    """The exact lines behind one statement; lines that follow each other are one source."""
    rows = sorted(statement.rows, key=lambda row: order.get(id(row), 0))
    runs = []
    for row in rows:
        last = runs[-1][-1] if runs else None
        if last and last.hit is row.hit and order.get(id(row), 0) - order.get(id(last), 0) == 1:
            runs[-1].append(row)
        else:
            runs.append([row])
    return [EvidenceQuote(run[0].hit, text) for run in runs if (text := _slice(run, statement.text, statement.said))]


def _needed(quotes, text):
    """(the quotes, how many of the first ones it takes to show every figure of the sentence)."""
    figures, shown, needed = evidence_numbers(text), set(), []
    for quote in sorted(quotes, key=lambda quote: -len(figures & evidence_numbers(quote.quote))):
        if not needed or (figures - shown) & evidence_numbers(quote.quote):
            needed.append(quote)
            shown |= evidence_numbers(quote.quote)
    return [*needed, *(quote for quote in quotes if quote not in needed)], len(needed)


def _joined(quotes):
    """[(quote, the ones it holds)]: lines of a passage that follow each other are one source, as far as it stays short."""
    result = []
    for quote in sorted(quotes, key=lambda quote: (quote.hit.chunk_index, quote.hit.content.find(quote.quote))):
        content = quote.hit.content
        start = content.find(quote.quote)
        if result and result[-1][0].hit is quote.hit:
            begun = content.find(result[-1][0].quote)
            ended = begun + len(result[-1][0].quote)
            end = max(ended, start + len(quote.quote))
            if start <= ended + 2 and end - begun <= _QUOTE_CHARS:
                result[-1] = EvidenceQuote(quote.hit, content[begun:end]), [*result[-1][1], quote]
                continue
        result.append((quote, [quote]))
    return result


def cited(paragraphs, rows, room):
    """[(quote, paragraph)]: at most `room` sources, first one for every statement, then the others."""
    order = {id(row): index for index, row in enumerate(rows)}
    wanted = []
    for text, statements in paragraphs:
        for rank, statement in enumerate(statements):
            quotes, needed = _needed(_quotes(statement, order), statement.text)
            wanted += [(place >= needed, place, rank, quote, text) for place, quote in enumerate(quotes)]
    # First what shows the figures. Every point has its first statement first, so a short room is spread over all points.
    chosen, seen = [], {}
    for _, _, _, quote, text in sorted(wanted, key=lambda row: row[:3]):
        key = quote.hit.chunk_id, quote.quote
        inside = next((known for known in seen if known[0] == key[0] and key[1] in known[1]), None)
        if inside:
            seen[inside].add(text)
        elif len(seen) < room:
            seen[key] = {text}
            chosen.append(quote)
    return [(quote, tuple(text for text, _ in paragraphs if any(text in seen[one.hit.chunk_id, one.quote] for one in held))) for quote, held in _joined(chosen)]


# ---- the answer ----
async def summary_answer(grounded, command, question, forced=True, section=()):
    """(content, citations, quotes, coverage, usage, all hits read), None when the question is not about whole documents.

    section: the passages of the one section to summarise, when they are known already.
    """
    settings = grounded.settings
    requested = (_by_document(section, command), True, False) if section else await _requested(grounded, command, question, forced)
    if requested is None:
        return None
    documents, section, everything = requested
    selected = len(command.association_document_ids or ()) if everything else len(documents)
    left_out, documents = documents[_MAX_DOCUMENTS:], documents[:_MAX_DOCUMENTS]
    async with grounded.execution.database.sessions() as session:
        if not await verify_hits(session, grounded, command, tuple(hit for hits in documents for hit in hits)):
            raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
    count, clock = len(documents), asyncio.get_running_loop().time
    wanted = max(1, 6 // count) if section else _POINTS.get(count, 1)
    outlines = [outline(hits, wanted, 9 if section and count == 1 else 0) for hits in documents]
    # "Mỗi tài liệu nói về gì" wants a sentence or two about each, not their summaries.
    asked = ' '.join(words(question))
    brief = not section and (count > 5 or bool(re.search(r'\b(?:[1-5]|mot|hai|ba|bon|nam|vai) (?:cau|dong)\b', asked))
             or count > 1 and not re.search(r'\b(?:tom|tong|khai quat|so luoc|chinh|summar\w*)\b', asked))
    parts = sum(1 if brief else len(one.parts) for one in outlines if one)
    writer, done = Writer(grounded, command), 0
    until = clock() + min(_LONGEST_SECONDS, max(0, seconds_left(settings.document_workflow_timeout_seconds) - _SPARE_SECONDS))

    async def progress():
        nonlocal done
        done += 1
        await report_progress('READING', min(done, parts), parts)
    await report_progress('READING', 0, parts)
    limit, room = min(settings.assistant_max_output_chars, settings.conversation_message_max_chars) - 160, settings.document_summary_max_citations
    paragraphs, citations, quotes, thinned = [], [], [], False
    for index, one in enumerate(outlines):
        if one is None:
            continue
        others = count - index
        # Time, space and sources one document does not need go to the ones after it.
        writer.until = clock() + (until - clock()) / others
        summary = await summarize_document(writer, one, reads=max(1, int((writer.until - clock()) / _CALL_SECONDS)),
            sentences={1: 4, 2: 3, 3: 2}.get(count, 1), cautions=count == 1 and not section, about=not section, points=not brief, progress=progress)
        if summary is None:
            continue
        blocks = fitted(summary, (limit - sum(len(text) + 2 for text in paragraphs)) // others, count > 1, _section_name(documents[index]) if section else '')
        thinned = thinned or summary.thinned
        for quote, supported in cited(blocks, one.rows, max(1, (room - len(quotes)) // others)):
            hit = quote.hit
            quotes.append(quote)
            citations.append(ContextCitation(hit.source_type, hit.external_source_id, hit.external_document_id,
                hit.title, cited_excerpt(quote), hit.score, hit.source_version, supported))
        paragraphs += [text for text, _ in blocks]
    if not citations:
        raise ExecutionError(ErrorCode.TIMEOUT if writer.late else ErrorCode.CONTEXT_NOT_FOUND)
    read = len({quote.hit.document_id for quote in quotes})
    partial = thinned or bool(left_out) or read < selected
    if left_out:
        paragraphs.append(f'Mới tóm tắt {read} trên {read + len(left_out)} tài liệu. Hãy chọn các tài liệu còn lại để xem tiếp.')
    elif read < selected:
        paragraphs.insert(0, 'Có tài liệu được chọn chưa đọc được nội dung, nên kết quả chưa bao quát toàn bộ tài liệu.')
    elif thinned:
        paragraphs.append('Tài liệu dài nên bản tóm tắt này đọc phần đầu của từng mục. Hãy hỏi riêng một mục để xem kỹ hơn.')
    hits = tuple(hit for group in documents for hit in group)
    coverage = DocumentReadCoverage(selected, read, min(len(hits), _MAX_CHUNKS), len(hits), min(writer.calls, _MAX_CALLS), partial)
    return '\n\n'.join(paragraphs), tuple(citations), tuple(quotes), coverage, writer.usage or ExecutionResult(None, 'SUCCEEDED'), hits
