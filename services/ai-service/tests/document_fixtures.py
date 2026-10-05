"""Synthetic files generated in memory; no customer documents or new test cases."""
from io import BytesIO
from zipfile import ZIP_DEFLATED, ZipFile

from docx import Document
from pypdf import PdfWriter
from pypdf.generic import DecodedStreamObject, DictionaryObject, NameObject, NumberObject


def pdf_bytes(text="PDF reference PDF-NEBULA-3819", *, pages=1, encrypted=False, image_only=False):
    writer = PdfWriter()
    for _ in range(pages):
        page = writer.add_blank_page(width=300, height=300)
        if image_only:
            image = DecodedStreamObject()
            image.set_data(b"\xff\xff\xff")
            image.update({NameObject("/Type"):NameObject("/XObject"), NameObject("/Subtype"):NameObject("/Image"),
                NameObject("/Width"):NumberObject(1), NameObject("/Height"):NumberObject(1),
                NameObject("/ColorSpace"):NameObject("/DeviceRGB"), NameObject("/BitsPerComponent"):NumberObject(8)})
            page[NameObject("/Resources")] = DictionaryObject({NameObject("/XObject"):DictionaryObject({NameObject("/Im0"):writer._add_object(image)})})
            instructions = b"q 100 0 0 100 0 0 cm /Im0 Do Q"
        elif text:
            font = DictionaryObject({NameObject("/Type"):NameObject("/Font"), NameObject("/Subtype"):NameObject("/Type1"), NameObject("/BaseFont"):NameObject("/Helvetica")})
            page[NameObject("/Resources")] = DictionaryObject({NameObject("/Font"):DictionaryObject({NameObject("/F1"):writer._add_object(font)})})
            escaped = text.replace("\\", "\\\\").replace("(", "\\(").replace(")", "\\)")
            instructions = ("BT /F1 12 Tf 10 200 Td ("+escaped+") Tj ET").encode("ascii")
        else:
            continue
        stream = DecodedStreamObject(); stream.set_data(instructions)
        page[NameObject("/Contents")] = writer._add_object(stream)
    if encrypted: writer.encrypt("synthetic-test-only")
    output = BytesIO(); writer.write(output)
    return output.getvalue()


def docx_bytes(paragraph="DOCX reference DOCX-AURORA-5294", table="Table reference TABLE-VEGA-6382"):
    document = Document(); document.add_paragraph(paragraph)
    if table:
        document.add_table(rows=1, cols=1).cell(0, 0).text = table
    output = BytesIO(); document.save(output)
    return output.getvalue()


def zip_bytes(entries):
    output = BytesIO()
    with ZipFile(output, "w", compression=ZIP_DEFLATED) as archive:
        for name, data in entries: archive.writestr(name, data)
    return output.getvalue()
