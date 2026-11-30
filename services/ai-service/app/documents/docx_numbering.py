"""Bounded Word list labels, read from numbering definitions instead of guessed."""

from dataclasses import dataclass
import re

from docx.oxml.ns import qn
from docx.opc.constants import RELATIONSHIP_TYPE as RT

from app.documents.models import DocumentError


def value(element, name, default=None):
    child = element.find(qn("w:" + name)) if element is not None else None
    return child.get(qn("w:val"), default) if child is not None else default


def integer(text, *, maximum=1000000):
    try:
        result = int(text)
    except (ValueError, TypeError):
        raise DocumentError("AI_DOCUMENT_INVALID_FILE") from None
    if not 0 <= result <= maximum:
        raise DocumentError("AI_DOCUMENT_INVALID_FILE")
    return result


def formatted(number, kind):
    if kind == "decimal":
        return str(number)
    if kind == "decimalZero":
        return str(number).zfill(2)
    if kind in {"upperLetter", "lowerLetter"} and number > 0:
        result = ""
        while number:
            number, remainder = divmod(number - 1, 26)
            result = chr(65 + remainder) + result
        return result.lower() if kind == "lowerLetter" else result
    if kind in {"upperRoman", "lowerRoman"} and 0 < number < 4000:
        result = ""
        for size, symbol in (
            (1000, "M"),
            (900, "CM"),
            (500, "D"),
            (400, "CD"),
            (100, "C"),
            (90, "XC"),
            (50, "L"),
            (40, "XL"),
            (10, "X"),
            (9, "IX"),
            (5, "V"),
            (4, "IV"),
            (1, "I"),
        ):
            count, number = divmod(number, size)
            result += symbol * count
        return result.lower() if kind == "lowerRoman" else result
    raise DocumentError("AI_DOCUMENT_UNSUPPORTED_STRUCTURE")


@dataclass(frozen=True)
class Level:
    start: int
    kind: str
    template: str
    restart: int
    legal: bool = False


class Numbering:
    def __init__(self, document):
        self.document = document
        parts = [
            rel.target_part
            for rel in document.part.rels.values()
            if rel.reltype == RT.NUMBERING and not rel.is_external
        ]
        if len(parts) > 1:
            raise DocumentError("AI_DOCUMENT_INVALID_FILE")
        self.root = parts[0].element if parts else None
        self.nums = (
            {item.get(qn("w:numId")): item for item in self.root.findall(qn("w:num"))}
            if self.root is not None
            else {}
        )
        self.abstracts = (
            {
                item.get(qn("w:abstractNumId")): item
                for item in self.root.findall(qn("w:abstractNum"))
            }
            if self.root is not None
            else {}
        )
        if self.root is not None and (
            len(self.nums) != len(self.root.findall(qn("w:num")))
            or len(self.abstracts) != len(self.root.findall(qn("w:abstractNum")))
            or None in self.nums
            or None in self.abstracts
        ):
            raise DocumentError("AI_DOCUMENT_INVALID_FILE")
        self.counters = {}
        self.levels = {}

    def properties(self, paragraph):
        num = None
        level = None
        style = paragraph.style
        visited = set()
        style_ids = []
        props = [paragraph._p.pPr]
        while style is not None:
            if style.style_id in visited or len(visited) >= 32:
                raise DocumentError("AI_DOCUMENT_INVALID_FILE")
            visited.add(style.style_id)
            style_ids.append(style.style_id)
            props.append(style.element.find(qn("w:pPr")))
            style = style.base_style
        for prop in props:
            numbering = prop.find(qn("w:numPr")) if prop is not None else None
            if num is None:
                num = value(numbering, "numId")
            if level is None:
                level = value(numbering, "ilvl")
        if num is None or num == "0":
            return None
        integer(num)
        # Heading numbering can derive its level from a paragraph style.
        if level is None:
            instance = self.nums.get(num)
            abstract = self.abstracts.get(value(instance, "abstractNumId"))
            matches = []
            for style_id in style_ids:
                matches = (
                    [
                        item.get(qn("w:ilvl"))
                        for item in abstract.findall(qn("w:lvl"))
                        if value(item, "pStyle") == style_id
                    ]
                    if abstract is not None
                    else []
                )
                if matches:
                    break
            if len(matches) > 1:
                raise DocumentError("AI_DOCUMENT_UNSUPPORTED_STRUCTURE")
            level = matches[0] if matches else "0"
        return num, integer(level, maximum=8)

    def definitions(self, num):
        if num in self.levels:
            return self.levels[num]
        instance = self.nums.get(num)
        abstract = self.abstracts.get(value(instance, "abstractNumId"))
        if abstract is None:
            raise DocumentError("AI_DOCUMENT_INVALID_FILE")
        if abstract.find(qn("w:numStyleLink")) is not None:
            raise DocumentError("AI_DOCUMENT_UNSUPPORTED_STRUCTURE")
        if any(
            key.endswith("}restartNumberingAfterBreak")
            and val not in {"0", "false", "off"}
            for key, val in abstract.attrib.items()
        ):
            raise DocumentError("AI_DOCUMENT_UNSUPPORTED_STRUCTURE")
        levels = {}
        for item in abstract.findall(qn("w:lvl")):
            index = integer(item.get(qn("w:ilvl")), maximum=8)
            if index in levels:
                raise DocumentError("AI_DOCUMENT_INVALID_FILE")
            levels[index] = item
        overrides = {}
        for override in instance.findall(qn("w:lvlOverride")):
            index = integer(override.get(qn("w:ilvl")), maximum=8)
            if index in overrides:
                raise DocumentError("AI_DOCUMENT_INVALID_FILE")
            overrides[index] = override
            replacement = override.find(qn("w:lvl"))
            if replacement is not None:
                levels[index] = replacement
        result = {}
        for index, item in levels.items():
            override = overrides.get(index)
            start = integer(value(override, "startOverride", value(item, "start", "0")))
            kind = value(item, "numFmt", "decimal")
            template = value(item, "lvlText", "")
            if len(template) > 256:
                raise DocumentError("AI_DOCUMENT_INVALID_FILE")
            restart = integer(value(item, "lvlRestart", str(index)), maximum=9)
            # Out-of-range restart specifications are ignored by Word.
            if restart > index:
                restart = index
            legal = item.find(qn("w:isLgl"))
            result[index] = Level(
                start,
                kind,
                template,
                restart,
                legal is not None
                and legal.get(qn("w:val"), "true") not in {"false", "0", "off"},
            )
        self.levels[num] = result
        return result

    def prefix(self, paragraph):
        props = self.properties(paragraph)
        if props is None:
            return ""
        num, index = props
        levels = self.definitions(num)
        if index not in levels:
            raise DocumentError("AI_DOCUMENT_INVALID_FILE")
        level = levels[index]
        counters = self.counters.setdefault(num, {})
        counters[index] = counters.get(index, level.start - 1) + 1
        if counters[index] > 1000000:
            raise DocumentError("AI_DOCUMENT_INVALID_FILE")
        for deeper, definition in levels.items():
            if deeper > index and definition.restart and index < definition.restart:
                counters.pop(deeper, None)
        if level.kind == "none":
            return ""
        if level.kind == "bullet":
            # Private-use glyphs depend on an Office font; use a neutral bullet.
            template = level.template
            return (
                template
                if template and all(not 0xE000 <= ord(c) <= 0xF8FF for c in template)
                else "•"
            ) + " "

        def replace(match):
            ref = int(match.group(1)) - 1
            if ref > index or ref not in levels:
                raise DocumentError("AI_DOCUMENT_UNSUPPORTED_STRUCTURE")
            target = levels[ref]
            return formatted(
                counters.get(ref, target.start),
                "decimal" if level.legal else target.kind,
            )

        marker = re.sub(r"%([1-9])", replace, level.template)
        if not marker:
            return ""
        return marker + " "
