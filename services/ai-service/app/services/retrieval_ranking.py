"""Deterministic fusion of independently ranked lexical/vector evidence, without another model call."""
from dataclasses import replace
import re
import unicodedata


def terms(text):
    return tuple(dict.fromkeys(re.findall(r"[^\W_]+", unicodedata.normalize("NFC", text).casefold())))


def fuse_hits(lexical, semantic, limit):
    ranks, hits, vector_scores = {}, {}, {}
    for branch in (lexical, semantic):
        for rank, hit in enumerate(branch, 1):
            hits.setdefault(hit.chunk_id, hit)
            ranks[hit.chunk_id] = ranks.get(hit.chunk_id, 0) + 1 / (60 + rank)
    for hit in semantic:
        vector_scores[hit.chunk_id] = hit.score
    ordered = sorted(hits, key=lambda identity: (-ranks[identity], -vector_scores.get(identity, 0), str(identity)))
    result, seen = [], set()
    for identity in ordered:
        hit = hits[identity]
        content = re.sub(r"\s+", " ", hit.content).strip()
        if content in seen:
            continue
        seen.add(content)
        result.append(replace(hit, score=ranks[identity]))
        if len(result) == limit:
            break
    return tuple(result)
