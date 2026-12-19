"""Render Word table geometry without promoting the first data row to headers."""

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


def int_value(element, default=0):
    if element is None:
        return default
    try:
        return int(element.get(qn("w:val")))
    except (ValueError, TypeError):
        raise DocumentError("AI_DOCUMENT_INVALID_FILE") from None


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
        yield Row(tuple(cells), marked)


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
    iterator = iter(geometry(table, cell_text))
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
        if row.header or (not data_started and header_candidate(row)):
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
