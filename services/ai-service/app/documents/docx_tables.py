"""Render Word table geometry without promoting the first data row to headers."""

from collections import deque
from dataclasses import dataclass
import re
import unicodedata

from docx.oxml.ns import qn
from docx.table import _Cell

from app.documents.models import DocumentError


MAX_COLUMNS = 256
MAX_HEADER_ROWS = 8
_LABELS = set(
    (
        "stt|no|number|name|full name|company|company name|business|business name|tax id|code|id|"
        "mobile phone|phone number|email address|product|product name|sku|ma hang|ten san pham|role|position|title|department|email|phone|address|date|year|period|description|type|status|"
        "fee|annual fee|membership fee|amount|price|quantity|unit|total|category|plan|"
        "item|origin|country of origin|material|manufacturer|model|location|region|"
        "author|publisher|edition|subject|course|credits|instructor|duration|deadline|"
        "parameter|measurement|value|result|method|sample id|temperature|weight|size|"
        "start time|end time|start date|end date|venue|activity|owner|notes|"
        "mat hang|ten hang|hien vat|xuat xu|nguon goc|chat lieu|vat lieu|nha san xuat|dia diem|khu vuc|"
        "tac gia|nha xuat ban|phien ban|chu de|mon hoc|hoc phan|so tin chi|giang vien|thoi luong|han nop|"
        "thong so|phep do|gia tri|ket qua|phuong phap|ma mau|nhiet do|khoi luong|kich thuoc|"
        "gio bat dau|gio ket thuc|ngay bat dau|ngay ket thuc|hoat dong|nguoi phu trach|"
        "ho ten|ten|ten doanh nghiep|doanh nghiep|cong ty|ten cong ty|ma so thue|ma|"
        "chuc vu|vai tro|bo phan|don vi|dien thoai|so dien thoai|dia chi|ngay|nam|ky|"
        "noi dung|mo ta|loai|trang thai|phi|hoi phi|muc phi|phi thuong nien|hoi phi thuong nien|"
        "phi gia nhap|phi gia han|so tien|don gia|so luong|don vi tinh|goi|goi hoi vien|"
        "quyen loi|dieu kien|thoi han|ghi chu|quy dinh|thong tin doanh nghiep"
    ).split("|")
)


def fold(text):
    value = unicodedata.normalize("NFD", text.casefold().replace("đ", "d"))
    value = "".join(char for char in value if not unicodedata.combining(char))
    return " ".join(re.findall(r"[^\W_]+", value))


def label(text, qualifier=False):
    text = re.sub(
        r"\((?:VNĐ|VND|đồng|USD|%)(?:\s*/\s*[^)]{1,12})?\)", "", text, flags=re.I
    )
    value = fold(text)
    return value in _LABELS or (
        qualifier and bool(re.fullmatch(r"(?:19|20)\d{2}", value))
    )


def column(index):
    result = ""
    while index >= 0:
        index, remainder = divmod(index, 26)
        result = chr(65 + remainder) + result
        index -= 1
    return result


@dataclass(frozen=True)
class Span:
    start: int
    width: int
    text: str
    inherited: bool = False


@dataclass(frozen=True)
class Row:
    cells: tuple
    header: bool
    strong: bool = False  # Every written cell is set in bold.


def int_value(element, default=0):
    if element is None:
        return default
    try:
        return int(element.get(qn("w:val")))
    except (ValueError, TypeError):
        raise DocumentError("AI_DOCUMENT_INVALID_FILE") from None


def in_bold(tr):
    runs = [run for run in tr.iter(qn("w:r")) if any((text.text or "").strip() for text in run.iter(qn("w:t")))]

    def bold(run):
        flag = run.find(f"{qn('w:rPr')}/{qn('w:b')}")
        return flag is not None and flag.get(qn("w:val"), "true") not in {"0", "false", "off"}
    return bool(runs) and all(bold(run) for run in runs)


def geometry(table, cell_text):
    grid = table._tbl.find(qn("w:tblGrid"))
    width = len(grid) if grid is not None else 0
    if not 1 <= width <= MAX_COLUMNS:
        raise DocumentError("AI_DOCUMENT_INVALID_FILE")
    vertical = {}
    for tr in table._tbl.tr_lst:
        props = tr.find(qn("w:trPr"))
        before = int_value(props.find(qn("w:gridBefore"))) if props is not None else 0
        after = int_value(props.find(qn("w:gridAfter"))) if props is not None else 0
        if not 0 <= before <= width or not 0 <= after <= width:
            raise DocumentError("AI_DOCUMENT_INVALID_FILE")
        cells = []
        position = before
        following = {}
        for tc in tr.tc_lst:
            tc_props = tc.find(qn("w:tcPr"))
            # Older horizontal-merge markup is different from gridSpan. Do not
            # silently read its continuation cells as independent data columns.
            if tc_props is not None and tc_props.find(qn("w:hMerge")) is not None:
                raise DocumentError("AI_DOCUMENT_INVALID_FILE")
            size = (
                int_value(tc_props.find(qn("w:gridSpan")), 1)
                if tc_props is not None
                else 1
            )
            if size < 1 or position + size > width:
                raise DocumentError("AI_DOCUMENT_INVALID_FILE")
            merge = tc_props.find(qn("w:vMerge")) if tc_props is not None else None
            mode = merge.get(qn("w:val"), "continue") if merge is not None else None
            if mode not in {None, "restart", "continue"}:
                raise DocumentError("AI_DOCUMENT_INVALID_FILE")
            text = cell_text(_Cell(tc, table))
            inherited = mode == "continue"
            if inherited:
                origin = vertical.get((position, size))
                if origin is None or text.strip():
                    raise DocumentError("AI_DOCUMENT_INVALID_FILE")
                text = origin
            if mode is not None:
                following[(position, size)] = text
            cells.append(Span(position, size, text, inherited))
            position += size
        if position + after != width:
            raise DocumentError("AI_DOCUMENT_INVALID_FILE")
        vertical = following
        flag = props.find(qn("w:tblHeader")) if props is not None else None
        marked = flag is not None and flag.get(qn("w:val"), "true") not in {
            "0",
            "false",
            "off",
        }
        yield Row(tuple(cells), marked, in_bold(tr))


def header_candidate(row, qualifier=False):
    nonempty = [cell for cell in row.cells if cell.text.strip()]
    if len(nonempty) < 2 or any(len(cell.text) > 100 for cell in nonempty):
        return False
    unknown = [cell.text for cell in nonempty if not label(cell.text, qualifier)]
    # One custom heading should not discard the labels of an otherwise clear header.
    return not unknown or (
        not qualifier and len(nonempty) >= 3 and len(unknown) == 1
        and len(unknown[0].split()) <= 6
        and re.fullmatch(r"[^\W\d_]+(?:[ /-][^\W\d_]+)*", unknown[0]) is not None
    )


# Columns are often named after periods: "Chỉ tiêu | 2026 | 2028", "Khoản mục | Quý 1 | Quý 2".
_PERIOD = re.compile(r"(?:năm |year |fy)?(?:19|20)\d{2}|(?:quý|tháng|kỳ|quarter|month) \d{1,2}(?:/(?:19|20)\d{2})?", re.I)


# "Giá đến 5 kg", "Price up to 5 kg": the figure bounds what the column holds, it is not a value of the first row.
_BOUNDED = re.compile(r"[^\W\d_]+(?: [^\W\d_]+)* (?:đến|tới|dưới|trên|từ|quá|up to|under|over|from|above|below) \d[\d.,]*(?: [^\W\d_]+){0,3}", re.I)


def names_columns(first, body, strong=False):
    """Tell column names from data by the table's shape, so that any subject's own headings are understood.

    Names are short, distinct and carry no figures, while the cells below them do.
    A two-column form ("Họ tên | …", "Ngày sinh | …") has its names on the left instead."""
    names = [" ".join(cell.split()) for cell in first]
    bounded = {index for index, name in enumerate(names) if index and _BOUNDED.fullmatch(name)
               and all(re.search(r"\d", row[index]) and not _BOUNDED.fullmatch(" ".join(row[index].split())) for row in body)}
    if len(names) < 2 or not body or any(
        not name or len(name) > 60 or len(name.split()) > 9 or name[-1] in ".;:?!"
        or "@" in name or (re.search(r"\d", name) and not _PERIOD.fullmatch(name) and index not in bounded)
        for index, name in enumerate(names)
    ) or len({fold(name) for name in names}) != len(names):
        return False
    if _PERIOD.fullmatch(names[0]) or any(_PERIOD.fullmatch(name) for name in names) and any(
            _PERIOD.fullmatch(" ".join(cell.split())) for row in body for cell in row):
        return False  # The periods are data here: a list of years, not a heading.
    if strong or any(_PERIOD.fullmatch(name) for name in names):
        return True
    known = sum(label(name) for name in names)
    figures = [
        sum(bool(re.search(r"\d", row[index])) for row in body) / len(body)
        for index in range(len(names))
    ]
    if len(names) == 2:
        return (len(body) >= 2 and max(figures) >= 0.8
                and not any(label(row[0]) for row in body))
    return bool(known) or max(figures) >= 0.5


def header_paths(rows, width):
    paths = [[] for _ in range(width)]
    for row in rows:
        for cell in row.cells:
            value = " ".join(cell.text.split())
            if value:
                for index in range(cell.start, cell.start + cell.width):
                    if value not in paths[index]:
                        paths[index].append(value)
    return [" / ".join(parts) for parts in paths]


def signature(row):
    return tuple(
        (cell.start, cell.width, " ".join(cell.text.split())) for cell in row.cells
    )


def table_lines(table, cell_text):
    grid = table._tbl.find(qn("w:tblGrid"))
    width = len(grid) if grid is not None else 0
    if not 1 <= width <= MAX_COLUMNS:
        raise DocumentError("AI_DOCUMENT_INVALID_FILE")
    rows = iter(geometry(table, cell_text))
    ahead = deque()

    def following():
        while ahead:
            yield ahead.popleft()
        for item in rows:
            yield item
            while ahead:
                yield ahead.popleft()

    def named_by_shape(row):
        def cells(item):
            return [cell.text for cell in item.cells]

        def plain(item):
            return len(item.cells) == width and all(cell.width == 1 for cell in item.cells)
        if not plain(row) or any(cell.inherited for cell in row.cells):
            return False
        while len(ahead) < 6 and (item := next(rows, None)) is not None:
            ahead.append(item)
        body = [item for item in ahead if plain(item)]
        return names_columns(cells(row), [cells(item) for item in body],
                             row.strong and not any(item.strong for item in body))

    iterator = following()
    pending = None
    paths = None
    headers = []
    titles = []
    data_started = False
    for row in iterator:
        if not any(cell.text.strip() for cell in row.cells):
            continue
        if (
            not data_started
            and not row.header
            and len(row.cells) == 1
            and row.cells[0].width == width
        ):
            value = row.cells[0].text.strip()
            if value:
                titles.append(value)
                yield value
            continue
        pending = row
        break
    while pending is not None:
        row = pending
        pending = None
        if not any(cell.text.strip() for cell in row.cells):
            pending=next(iterator,None)
            continue
        # Below its header the first row of data may look like one too: "Emergency | Ground floor | no visits" above "2 pm to 7 pm".
        if row.header or (not data_started and (header_candidate(row) or paths is None and named_by_shape(row))):
            headers = [row]
            for next_row in iterator:
                child = any(
                    cell.width > 1 for cell in headers[-1].cells
                ) and header_candidate(next_row, True)
                if next_row.header or (not data_started and child):
                    if len(headers) >= MAX_HEADER_ROWS:
                        raise DocumentError("AI_DOCUMENT_INVALID_FILE")
                    headers.append(next_row)
                else:
                    pending = next_row
                    break
            paths = header_paths(headers, width)
            # Render headers as their own original text once, including empty tables.
            for head in headers:
                yield " | ".join(cell.text for cell in head.cells if cell.text)
            if pending is None:
                break
            continue
        if paths is not None and any(
            signature(row) == signature(head) for head in headers
        ):
            pending = next(iterator, None)
            continue
        fields = []
        for cell in row.cells:
            value = cell.text.strip() or "[trống]"
            end = cell.start + cell.width - 1
            position = column(cell.start) + (
                ("-" + column(end)) if cell.width > 1 else ""
            )
            if paths is not None and cell.width == 1 and paths[cell.start]:
                name = paths[cell.start]
                if paths.count(name) > 1:
                    name += f" [cột {position}]"
            else:
                name = f"Cột {position}" + (" (ô gộp)" if cell.width > 1 else "")
            fields.append(f"{name}: {value}")
        if fields:
            prefix = (" / ".join(titles) + " | ") if titles else ""
            yield prefix + " | ".join(fields)
        data_started = True
        pending = next(iterator, None)
