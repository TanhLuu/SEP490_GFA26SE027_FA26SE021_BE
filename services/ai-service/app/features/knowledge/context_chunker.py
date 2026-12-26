"""Deterministic bounded character chunks; estimates are not provider tokens."""
from dataclasses import dataclass, field
from hashlib import sha256
import re

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.documents.docx_tables import names_columns

# A narrow rejection guard, not a complete DLP system. Integration owners must
# supply approved/minimized projection text, never arbitrary source object dumps.
_FORBIDDEN = re.compile(
    r"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----|"
    r"\b(?:sk-(?:proj-|ant-)?[A-Za-z0-9_-]{20,}|AIza[A-Za-z0-9_-]{30,})\b|"
    r"\beyJ[A-Za-z0-9_-]+\.eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\b|"
    r"\bAuthorization\s*:\s*\S+|\bBearer\s+\S+|"
    r"\b(?:password|api[_ -]?key|client[_ -]?secret)\s*[:=]\s*\S+",
    re.IGNORECASE,
)


@dataclass(frozen=True)
class Chunk:
    content: str = field(repr=False)
    content_sha256: str


def normalize_content(content: str, settings: Settings) -> str:
    if "\x00" in content:
        raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
    normalized = content.replace("\r\n", "\n").replace("\r", "\n").strip()
    if not normalized:
        raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
    if len(normalized) > settings.context_max_document_chars:
        raise ExecutionError(ErrorCode.CONTEXT_DOCUMENT_TOO_LARGE)
    if _FORBIDDEN.search(normalized):
        raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
    return normalized


_NAMED_HEADING = re.compile(r"^(phần|chương|mục|điều|bài|lesson|chapter)\s+([0-9]+[a-zđ]?|[ivxlcdm]+)\b", re.IGNORECASE)
_NUMBERED_HEADING = re.compile(r"^(?:(\d+(?:\.\d+){0,3})|([IVXLCDM]+))[.)]\s+\S")
_MARKDOWN_HEADING = re.compile(r"^(#{1,9}) (?!\|)(\S.*)$")  # "# | Risk | Impact" names the columns of a table.
_NAMED_LEVELS = {"phần": 0, "chương": 1, "chapter": 1, "mục": 2, "bài": 2, "lesson": 2, "điều": 3}
_PATH_LABEL_CHARS = 90


def outline_label(text: str | None) -> str:
    return " ".join((text or "").split())[:_PATH_LABEL_CHARS]


def _heading_level(line: str) -> int | None:
    """Level of a document heading line (Phần > Chương > Mục > Điều > numbered), or None for body text."""
    named = _NAMED_HEADING.match(line)
    # "Điều 4 của Luật này quy định…" is prose when it runs on; "Điều 4. Hội viên phải…" is an article in one paragraph.
    if named and (len(line) <= 300 or line[named.end():named.end() + 1] in (".", ":")):
        return _NAMED_LEVELS[named.group(1).casefold()]
    # Short numbered or all-caps lines are headings; numbered list items read as sentences and stay body text.
    if len(line) > 100 or line.endswith((".", ";", ",", ":")):
        return None
    numbered = _NUMBERED_HEADING.match(line)
    if numbered:
        # Below "Điều": "1. Quyền của hội viên" is a clause of the article above it, never its replacement.
        return 1 if numbered.group(2) else 4 + numbered.group(1).count(".")
    letters = [char for char in line if char.isalpha()]
    if len(letters) >= 6 and all(char.isupper() for char in letters):
        return 1
    return None


def _pieces(paragraph: str, budget: int) -> list[str]:
    """A paragraph as pieces of at most `budget` characters, split between sentences, else between words."""
    if len(paragraph) <= budget:
        return [paragraph]
    pieces, current = [], ""
    for sentence in re.split(r"(?<=[.!?;:])\s+", paragraph):
        while len(sentence) > budget:
            cut = sentence.rfind(" ", budget // 2, budget)
            cut = cut if cut > 0 else budget
            if current:
                pieces.append(current)
                current = ""
            pieces.append(sentence[:cut].strip())
            sentence = sentence[cut:].strip()
        if current and len(current) + 1 + len(sentence) > budget:
            pieces.append(current)
            current = sentence
        else:
            current = f"{current} {sentence}".strip()
    if current:
        pieces.append(current)
    return [piece for piece in pieces if piece]


def _word_headers(top, lower, first_row):
    """Recognize one interior span with left and right anchors in legacy Word."""
    if not all(line.endswith('\t') and '|' not in line for line in (lower, first_row)):
        return None
    sub = [s.strip() for s in lower[:-1].split('\t')]
    width = len(sub)
    if not (3 <= len(top) < width <= 64 and first_row.count('\t') == width):
        return None
    filled = [i for i, label in enumerate(sub) if label]
    if (not filled or not filled[0] or filled[-1] == width - 1
            or len(filled) != width - len(top) + 1
            or filled[-1] - filled[0] + 1 != len(filled)):
        return None
    labels = [s.strip() for s in top]
    if any(not s or not any(c.isalpha() for c in s) for s in labels + [sub[i] for i in filled]):
        return None
    start = filled[0]
    return labels[:start] + [labels[start] + ' / ' + sub[i] for i in filled] + labels[start + 1:]


def _named_word_rows(lines: list[str]) -> list[str]:
    """Attach the column names of a binary Word table to each of its rows, as for a .docx table."""
    result, index = [], 0
    while index < len(lines):
        block = []
        while index + len(block) < len(lines) and lines[index + len(block)].endswith('\t') and (
                '|' not in lines[index + len(block)]):
            cells = [cell.strip() for cell in lines[index + len(block)][:-1].split('\t')]
            if not 2 <= len(cells) <= 64 or (block and len(cells) != len(block[0])):
                break
            block.append(cells)
        if len(block) >= 2 and names_columns(block[0], block[1:7]):
            result.append(' | '.join(block[0]))
            result.extend(' | '.join(f'{name}: {value or "[trống]"}' for name, value in zip(block[0], row))
                          for row in block[1:])
        else:
            result.extend(lines[index:index + max(1, len(block))])
        index += max(1, len(block))
    return result


def _table_lines(text: str):
    """Keep Markdown table labels with their values even across chunk boundaries."""
    lines = _named_word_rows(text.split('\n'))
    index = 0
    while index < len(lines):
        raw = lines[index]
        index += 1
        # Binary Word uses a trailing tab after each cell. Preserve boundaries
        # before whitespace normalization, including blank internal cells.
        if '\t' in raw and '|' not in raw:
            cells = raw.removesuffix('\t').split('\t')
            if raw.endswith('\t') and index + 1 < len(lines):
                labels = _word_headers(cells, lines[index], lines[index + 1])
                if labels and sum(map(len, labels)) <= 600:
                    yield ' | '.join(labels)
                    index += 1
                    continue
            if 2 <= len(cells) <= 64 and cells[0].strip() and (
                    raw.endswith('\t') or len(cells) >= 3):
                yield ' | '.join(cell.strip() or '[trống]' for cell in cells)
                continue
        if '|' not in raw or index + 1 >= len(lines) or '\\|' in raw:
            yield raw
            continue
        labels = [part.strip() for part in raw.strip().strip('|').split('|')]
        separators = lines[index].strip().strip('|').split('|')
        if (not 2 <= len(labels) <= 64 or len(set(labels)) != len(labels)
                or any(not label or len(label) > 70 or ':' in label for label in labels)
                or len(labels) != len(separators)
                or not all(re.fullmatch(r':?-{3,}:?', cell.strip()) for cell in separators)):
            yield raw
            continue
        end = index + 1
        expanded = 0
        rows = []
        while end < len(lines) and '|' in lines[end]:
            values = [value.strip() for value in lines[end].strip().strip('|').split('|')]
            if len(values) != len(labels) or '\\|' in lines[end]:
                rows = []
                break
            row = ' | '.join(f'{key}: {value or "[trống]"}' for key, value in zip(labels, values))
            expanded += len(row)
            if expanded > 4 * len(text):
                rows = []
                break
            rows.append(row)
            end += 1
        if rows:
            yield from rows
            index = end
        else:
            yield raw


def _heading_entries(normalized: str) -> list[tuple[int | None, str]]:
    """Every line with its heading level, or None for body text."""
    entries, article = [], None  # (depth of its style, level) of the last styled "Điều 2".
    for raw in _table_lines(normalized):
        line = " ".join(raw.split())
        if not line:
            continue
        marked = _MARKDOWN_HEADING.fullmatch(line)
        if marked:
            line = marked[2]
        level = _heading_level(line) if not marked or _NAMED_HEADING.match(line) else len(marked[1]) - 1
        if marked and _NAMED_HEADING.match(line):
            article = (len(marked[1]), level) if level is not None else None
        elif marked and article and len(marked[1]) > article[0]:
            level = max(level, article[1] + len(marked[1]) - article[0])  # "2.1 Giấy khen" in a smaller style belongs to the "Điều 2" above it.
        elif marked:
            article = None
        if (level is not None and not marked and entries and entries[-1][0] is not None
                and _NAMED_HEADING.fullmatch(entries[-1][1])
                and not _NAMED_HEADING.match(line) and not _NUMBERED_HEADING.match(line)):
            # "Chương I" followed by its caption line ("QUY ĐỊNH CHUNG") is one heading.
            entries[-1] = (entries[-1][0], f"{entries[-1][1]}. {line}"[:_PATH_LABEL_CHARS])
            continue
        entries.append((level, line))
    return entries


def _with_empty_headings(entries: list[tuple[int | None, str]], name: str) -> list[tuple[int | None, str]]:
    """Keep the text of headings that nothing follows. "Điều 2. Không hút thuốc trong kho." is a whole article and
    "1. Đơn đề nghị" an item of a list; a table of contents only repeats headings that come later."""
    def plain(line):
        return line.rstrip(" .").casefold()

    empty = [level is not None and len(line) <= _PATH_LABEL_CHARS
             and (following is None or (following[0] is not None and following[0] <= level))
             for (level, line), following in zip(entries, [*entries[1:], None])]
    written = {plain(line) for (level, line), alone in zip(entries, empty) if level is not None and not alone}

    def listed(line, alone):
        """"Điều 5. Đại hội ...... 6" in the table of contents."""
        page = re.search(r"[\s.…·_]+\d+$", line)
        return bool(page and plain(line[:page.start()]) in written) or alone and plain(line) in written

    result = []
    for (level, line), alone in zip(entries, empty):
        if level is not None and listed(line, alone) or (
                alone and len(entries) > 1 and line.casefold() == name.casefold()):
            continue
        if not alone:
            result.append((level, line))
        elif _NAMED_HEADING.match(line):
            result.extend(((level, line), (None, line)))
        else:
            result.append((None, line))
    return result


def structured_sections(normalized: str, title: str | None) -> list[tuple[str, list[str]]]:
    """The document as (chunk prefix, body lines) per Phần/Chương/Mục/Điều section; the prefix names the document and
    its section path, e.g. "[Quy chế hội viên › Chương II › Điều 5. Phí hội viên]" and a newline."""
    name = outline_label(title)
    entries = _with_empty_headings(_heading_entries(normalized), name)
    sections, path, body = [], [], []
    for level, line in entries:
        if level is None:
            body.append(line)
            continue
        if body:
            sections.append((tuple(label for _, label in path), body))
            body = []
        path = [entry for entry in path if entry[0] < level] + [(level, line[:_PATH_LABEL_CHARS])]
        if len(line) > _PATH_LABEL_CHARS:
            body.append(line)
    if body:
        sections.append((tuple(label for _, label in path), body))
    result = []
    for labels, lines in sections:
        trail = " › ".join(value for value in (name, *labels) if value)
        result.append((f"[{trail}]\n" if trail else "", lines))
    return result


def make_chunk(content: str, chunks: list) -> None:
    if len(chunks) >= 4096:
        raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
    chunks.append(Chunk(content, sha256(content.encode("utf-8")).hexdigest()))


def chunk_structured(normalized: str, title: str | None, settings: Settings) -> tuple[Chunk, ...]:
    """Association documents: chunks never cross a Phần/Chương/Mục/Điều boundary, and each starts with its place in
    the document ("[Quy chế hội viên › Chương II › Điều 5. Phí hội viên]"), so search, ranking and the model always
    know which document and article a passage belongs to. Long sections split between paragraphs/sentences.
    AI_CONTEXT_SPLITTER=langchain splits the same sections with LangChain (app.features.execution.langchain_adapters)."""
    if settings.context_splitter == "langchain":
        from app.features.execution.langchain_adapters import chunk_structured_langchain
        return chunk_structured_langchain(normalized, title, settings)
    size, overlap = settings.context_chunk_size_chars, settings.context_chunk_overlap_chars
    chunks = []

    def emit(prefix, text):
        make_chunk(prefix + text, chunks)

    for prefix, lines in structured_sections(normalized, title):
        budget = max(400, size - len(prefix))
        current = ""
        for paragraph in lines:
            for piece in _pieces(paragraph, budget):
                if current and len(current) + 1 + len(piece) > budget:
                    emit(prefix, current)
                    # A short tail of the previous chunk keeps a sentence that continues across the split.
                    tail = current[-overlap:].split(" ", 1)[-1] if overlap else ""
                    current = tail if tail and len(tail) + 1 + len(piece) <= budget else ""
                current = f"{current}\n{piece}" if current else piece
        if current:
            emit(prefix, current)
    return tuple(chunks)


def chunk_content(normalized: str, settings: Settings) -> tuple[Chunk, ...]:
    chunks, start = [], 0
    size, overlap = settings.context_chunk_size_chars, settings.context_chunk_overlap_chars
    while start < len(normalized):
        end = min(start + size, len(normalized))
        if end < len(normalized):
            # Prefer whitespace in the final quarter, but preserve forward
            # progress even when configured overlap is almost the chunk size.
            lower = max(start + overlap + 1, end - size // 4)
            for position in range(end - 1, lower - 1, -1):
                if normalized[position].isspace():
                    end = position + 1
                    break
        content = normalized[start:end]
        if content.strip():
            if len(chunks) >= 4096:
                raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
            chunks.append(Chunk(content, sha256(content.encode("utf-8")).hexdigest()))
        if end == len(normalized):
            break
        start = end - overlap
    return tuple(chunks)
