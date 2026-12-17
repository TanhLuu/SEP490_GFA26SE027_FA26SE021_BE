"""Linearize supported Office Math without calculating or dropping operands."""
import re

from docx.oxml.ns import qn

from app.documents.models import DocumentError


def _unsupported():
    raise DocumentError("AI_DOCUMENT_UNSUPPORTED_STRUCTURE")


def _operand(text):
    if not text.strip():
        _unsupported()
    return text if re.fullmatch(r"[^\W\d_]|[0-9]+(?:[.,][0-9]+)?", text) else f"({text})"


def _matrix(node, depth):
    rows = []
    width = None
    for row in node.findall(qn("m:mr")):
        cells = [equation(cell, depth + 1).strip() for cell in row.findall(qn("m:e"))]
        if (not cells or not all(cells) or len(cells) > 64 or len(rows) >= 64
                or (width is not None and len(cells) != width)):
            _unsupported()
        width = len(cells)
        rows.append("[" + ", ".join(cells) + "]")
    if not rows:
        _unsupported()
    return "[" + ", ".join(rows) + "]"


def _operator(node, part):
    props = node.find(qn("m:naryPr"))
    if props is None:
        _unsupported()
    char = props.find(qn("m:chr"))
    symbol = char.get(qn("m:val")) if char is not None else None
    if symbol not in {"∑", "∫", "∏", "∬", "∮"}:
        _unsupported()
    for name, marker in (("sub", "_"), ("sup", "^")):
        hide = props.find(qn("m:" + name + "Hide"))
        hidden = hide is not None and hide.get(qn("m:val"), "1") not in {"0", "false", "off"}
        limit = part(name) if node.find(qn("m:" + name)) is not None else ""
        if hidden and limit:
            _unsupported()
        if limit:
            symbol += marker + "(" + limit + ")"
    return symbol + " " + _operand(part("e"))


def equation(node, depth=0):
    if depth > 32:
        _unsupported()

    def part(name):
        children = node.findall(qn("m:" + name))
        if len(children) != 1:
            _unsupported()
        return equation(children[0], depth + 1).strip()

    if node.tag == qn("m:t"):
        return node.text or ""
    if node.tag in {qn("m:" + name) for name in (
            "oMathPara", "oMath", "r", "num", "den", "e", "sup", "sub", "deg")}:
        value = "".join(equation(child, depth + 1) for child in node
                        if child.tag not in {qn("m:rPr"), qn("w:rPr"), qn("m:oMathParaPr")})
        if node.tag == qn("m:oMath") and not value.strip():
            _unsupported()
        return value
    if node.tag == qn("m:f"):
        style = node.find(qn("m:fPr") + "/" + qn("m:type"))
        if style is not None and style.get(qn("m:val")) not in {"bar", "skw", "lin"}:
            _unsupported()
        return f"({_operand(part('num'))} / {_operand(part('den'))})"
    if node.tag in {qn("m:sSup"), qn("m:sSub"), qn("m:sSubSup")}:
        value = _operand(part("e"))
        if node.tag != qn("m:sSup"):
            value += "_" + _operand(part("sub"))
        if node.tag != qn("m:sSub"):
            value += "^" + _operand(part("sup"))
        return value
    if node.tag == qn("m:rad"):
        degree = part("deg") if node.find(qn("m:deg")) is not None else ""
        if degree not in {"", "2"}:
            _unsupported()
        return "√" + _operand(part("e"))
    if node.tag == qn("m:m"):
        return _matrix(node, depth)
    if node.tag == qn("m:nary"):
        return _operator(node, part)
    if node.tag == qn("m:d"):
        props = node.find(qn("m:dPr"))
        def delimiter(name, default):
            item = props.find(qn("m:" + name)) if props is not None else None
            return item.get(qn("m:val"), default) if item is not None else default
        edges = delimiter("begChr", "("), delimiter("endChr", ")")
        if edges not in {("(", ")"), ("[", "]"), ("{", "}"), ("|", "|")}:
            _unsupported()
        content = part("e")
        if not content:
            _unsupported()
        return edges[0] + content + edges[1]
    # Unknown layouts must not collapse into a different expression.
    _unsupported()
