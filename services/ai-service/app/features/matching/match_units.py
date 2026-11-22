"""Short, lossless match fragments. Explicit posts cannot inject section markers into another post."""
import re
import json
from dataclasses import dataclass
from hashlib import sha256

# At most 6000 UTF-8 bytes even with four-byte characters; a 31-item embedding batch does not truncate it.
MAX_UNIT_CHARS = 1500
_POST = re.compile(r"^<<POST (BUY|SELL) ([0-9A-Za-z-]{1,128})>>$")


@dataclass(frozen=True)
class MatchUnitText:
    kind: str
    direction: str | None
    external_post_id: str | None
    content: str
    post_version: int | None = None
    category_code: str | None = None
    parent_category_code: str | None = None

    @property
    def content_sha256(self) -> str:
        value = json.dumps([self.category_code, self.parent_category_code, self.content], ensure_ascii=False,
            separators=(',', ':')) if self.category_code or self.parent_category_code else self.content
        return sha256(value.encode("utf-8")).hexdigest()


def fragments(text: str) -> tuple[str, ...]:
    remaining = "\n".join(line.strip() for line in text.splitlines() if line.strip())
    result = []
    while remaining:
        cut = len(remaining)
        if cut > MAX_UNIT_CHARS:
            cut = remaining.rfind(" ", MAX_UNIT_CHARS // 2, MAX_UNIT_CHARS + 1)
            if cut < 0:
                cut = MAX_UNIT_CHARS
        result.append(remaining[:cut])
        remaining = remaining[cut:].lstrip()
    return tuple(result)


def split_profile(profile_text: str) -> tuple[MatchUnitText, ...]:
    """Compatibility for old service projections; new B2B supplies structured posts separately."""
    sections = [(None, None, [])]
    for line in profile_text.splitlines():
        marker = _POST.match(line.strip())
        if marker:
            sections.append((marker.group(1), marker.group(2), []))
        else:
            sections[-1][2].append(line)
    return tuple(MatchUnitText("POST" if direction else "PROFILE", direction, post, fragment)
                 for direction, post, lines in sections for fragment in fragments("\n".join(lines)))


def split_projection(profile_text: str, posts) -> tuple[MatchUnitText, ...]:
    if posts is None:
        return split_profile(profile_text)
    result = [MatchUnitText("PROFILE", None, None, fragment) for fragment in fragments(profile_text)]
    for post in sorted(posts, key=lambda item: str(item.external_post_id)):
        result.extend(MatchUnitText("POST", post.direction, str(post.external_post_id), fragment, post.post_version,
                                   getattr(post, 'category_code', None), getattr(post, 'parent_category_code', None))
                      for fragment in fragments(post.content))
    return tuple(result)


def complement(direction: str | None) -> str | None:
    return {"BUY": "SELL", "SELL": "BUY"}.get(direction or "")
