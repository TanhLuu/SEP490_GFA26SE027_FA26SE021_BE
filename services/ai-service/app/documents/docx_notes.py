"""Inline referenced Word notes; do not mix unreferenced notes into business rules."""

import re
from docx.oxml import parse_xml
from docx.oxml.ns import qn

from app.documents.models import DocumentError
from app.documents.docx_math import equation


class Notes:
    def __init__(self, document, max_chars):
        self.document = document
        self.max_chars = max_chars
        self.roots = {}
        self.active = set()
        self.cache = {}
        for kind in ("footnote", "endnote"):
            reltype = (
                "http://schemas.openxmlformats.org/officeDocument/2006/relationships/"
                + kind
                + "s"
            )
            matches = [
                rel for rel in document.part.rels.values() if rel.reltype == reltype
            ]
            if len(matches) > 1 or any(rel.is_external for rel in matches):
                raise DocumentError("AI_DOCUMENT_INVALID_FILE")
            notes = {}
            if matches:
                root = parse_xml(matches[0].target_part.blob)
                if root.tag != qn("w:" + kind + "s"):
                    raise DocumentError("AI_DOCUMENT_INVALID_FILE")
                if any(
                    next(root.iter(qn("w:" + tag)), None) is not None
                    for tag in ("ins", "del", "moveFrom", "moveTo")
                ):
                    raise DocumentError("AI_DOCUMENT_UNSUPPORTED_STRUCTURE")
                for note in root.findall(qn("w:" + kind)):
                    identity = note.get(qn("w:id"))
                    if (
                        identity is None
                        or not re.fullmatch(r"-?\d{1,10}", identity)
                        or identity in notes
                    ):
                        raise DocumentError("AI_DOCUMENT_INVALID_FILE")
                    notes[identity] = note
            self.roots[kind] = notes

    def text(self, paragraph, render_note):
        total = 0

        def walk(node):
            nonlocal total
            if node.tag in {qn("m:oMath"), qn("m:oMathPara")}:
                value = equation(node)
            elif node.tag == qn("w:t"):
                value = node.text or ""
            elif node.tag == qn("w:r") and (align := node.find(qn("w:rPr") + "/" + qn("w:vertAlign"))) is not None:
                content = "".join(walk(child) for child in node)
                marker = {"superscript": "^", "subscript": "_"}.get(align.get(qn("w:val")))
                if marker and content and re.fullmatch(r"[\d+\-]+", content):
                    return marker + (content if len(content) == 1 else f"({content})")
                return content
            elif node.tag == qn("w:tab"):
                value = "\t"
            elif node.tag == qn("w:noBreakHyphen"):
                value = "‑"
            elif node.tag in {qn("w:br"), qn("w:cr")}:
                value = "\n"
            elif node.tag in {qn("w:footnoteReference"), qn("w:endnoteReference")}:
                kind = (
                    "footnote" if node.tag == qn("w:footnoteReference") else "endnote"
                )
                identity = node.get(qn("w:id"))
                if identity is None or not re.fullmatch(r"\d{1,10}", identity):
                    raise DocumentError("AI_DOCUMENT_INVALID_FILE")
                key = (kind, identity)
                note = self.roots[kind].get(identity)
                if (
                    note is None
                    or note.get(qn("w:type"), "normal") != "normal"
                    or key in self.active
                    or len(self.active) >= 16
                ):
                    raise DocumentError("AI_DOCUMENT_INVALID_FILE")
                if key not in self.cache:
                    self.active.add(key)
                    try:
                        self.cache[key] = render_note(note, kind)
                    finally:
                        self.active.remove(key)
                content = self.cache[key]
                label = "Chú thích" if kind == "footnote" else "Chú thích cuối tài liệu"
                if not content.strip():
                    raise DocumentError("AI_DOCUMENT_TEXT_NOT_FOUND")
                value = f" [{label}: {content}]"
            elif node.tag in {
                qn("w:p"),
                qn("w:r"),
                qn("w:hyperlink"),
                qn("w:smartTag"),
                qn("w:sdt"),
                qn("w:sdtContent"),
                qn("w:fldSimple"),
            }:
                return "".join(walk(child) for child in node)
            elif node.tag in {
                qn("w:ins"),
                qn("w:del"),
                qn("w:moveFrom"),
                qn("w:moveTo"),
            }:
                # Resolving tracked revisions requires choosing a document view.
                raise DocumentError("AI_DOCUMENT_UNSUPPORTED_STRUCTURE")
            else:
                return ""
            total += len(value)
            if total > self.max_chars:
                raise DocumentError("AI_CONTEXT_DOCUMENT_TOO_LARGE", 413)
            return value

        return walk(paragraph._p)
