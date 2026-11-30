"""Synthetic Office file bytes; never read customer documents."""

from io import BytesIO

from docx import Document
from docx.oxml import OxmlElement
from docx.oxml.ns import qn


def docx_bytes(document):
    stream = BytesIO()
    document.save(stream)
    return stream.getvalue()


def marked(row):
    flag = OxmlElement("w:tblHeader")
    row._tr.get_or_add_trPr().append(flag)


def table_file(rows, headers=False):
    document = Document()
    document.add_paragraph("Quy định hội phí năm 2026.")
    table = document.add_table(rows=len(rows), cols=len(rows[0]))
    for row, values in zip(table.rows, rows):
        for cell, value in zip(row.cells, values):
            cell.text = value
    if headers:
        marked(table.rows[0])
    return document, table


def set_row_gap(row, name, value):
    item = OxmlElement("w:" + name)
    item.set(qn("w:val"), str(value))
    row._tr.get_or_add_trPr().append(item)
