"""Generate real OOXML numbering and note parts, without Office automation."""

from io import BytesIO
from xml.etree import ElementTree as ET
from zipfile import ZipFile, ZIP_DEFLATED

from docx.oxml import OxmlElement
from docx.oxml.ns import qn

from tests.documents.files import docx_bytes


def element(name, value=None):
    result = OxmlElement("w:" + name)
    if value is not None:
        result.set(qn("w:val"), str(value))
    return result


def define_list(document, levels, num=100, start_override=None):
    root = document.part.numbering_part.element
    abstract = element("abstractNum")
    abstract.set(qn("w:abstractNumId"), str(num))
    for index, spec in enumerate(levels):
        level = element("lvl")
        level.set(qn("w:ilvl"), str(index))
        for name, value in {"start": 1, **spec}.items():
            level.append(element(name, value))
        abstract.append(level)
    root.append(abstract)
    instance = element("num")
    instance.set(qn("w:numId"), str(num))
    instance.append(element("abstractNumId", num))
    if start_override is not None:
        override = element("lvlOverride")
        override.set(qn("w:ilvl"), "0")
        override.append(element("startOverride", start_override))
        instance.append(override)
    root.append(instance)
    return instance, abstract


def listed(document, text, level=0, num=100, style=None):
    paragraph = document.add_paragraph(text, style)
    props = paragraph._p.get_or_add_pPr()
    numbering = element("numPr")
    numbering.append(element("ilvl", level))
    numbering.append(element("numId", num))
    props.append(numbering)
    return paragraph


def reference(paragraph, identity, kind="footnote"):
    item = element(kind + "Reference")
    item.set(qn("w:id"), str(identity))
    paragraph.add_run()._r.append(item)


def with_notes(document, notes, kind="footnote", external=False):
    source = docx_bytes(document)
    target = BytesIO()
    relns = "http://schemas.openxmlformats.org/package/2006/relationships"
    typesns = "http://schemas.openxmlformats.org/package/2006/content-types"
    xmlns = "http://schemas.openxmlformats.org/wordprocessingml/2006/main"
    root = ET.Element("{" + xmlns + "}" + kind + "s")
    for identity, content in notes.items():
        note = ET.SubElement(
            root, "{" + xmlns + "}" + kind, {"{" + xmlns + "}id": str(identity)}
        )
        if isinstance(content, str):
            paragraph = ET.SubElement(note, "{" + xmlns + "}p")
            run = ET.SubElement(paragraph, "{" + xmlns + "}r")
            ET.SubElement(run, "{" + xmlns + "}t").text = content
        else:
            note.append(ET.fromstring(content.xml))
    with ZipFile(BytesIO(source)) as archive, ZipFile(target, "w", ZIP_DEFLATED) as out:
        for info in archive.infolist():
            data = archive.read(info)
            if info.filename == "word/_rels/document.xml.rels":
                tree = ET.fromstring(data)
                attrs = {
                    "Id": "rIdSynthetic" + kind,
                    "Type": xmlns.replace(
                        "/wordprocessingml/2006/main",
                        "/officeDocument/2006/relationships/",
                    )
                    + kind
                    + "s",
                    "Target": "https://never-fetch.invalid/notes"
                    if external
                    else kind + "s.xml",
                }
                if external:
                    attrs["TargetMode"] = "External"
                ET.SubElement(tree, "{" + relns + "}Relationship", attrs)
                data = ET.tostring(tree)
            elif info.filename == "[Content_Types].xml":
                tree = ET.fromstring(data)
                ET.SubElement(
                    tree,
                    "{" + typesns + "}Override",
                    {
                        "PartName": "/word/" + kind + "s.xml",
                        "ContentType": "application/vnd.openxmlformats-officedocument.wordprocessingml."
                        + kind
                        + "s+xml",
                    },
                )
                data = ET.tostring(tree)
            out.writestr(info.filename, data)
        out.writestr("word/" + kind + "s.xml", ET.tostring(root))
    return target.getvalue()
