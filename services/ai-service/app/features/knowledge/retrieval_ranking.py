"""Deterministic fusion of independently ranked lexical/vector evidence, without another model call."""
from dataclasses import replace
import re
import unicodedata


def terms(text):
    return tuple(dict.fromkeys(re.findall(r"[^\W_]+", unicodedata.normalize("NFC", text).casefold())))


def fuse_hits(lexical, semantic, limit):
    return _fuse_rankings((lexical,semantic),limit,{hit.chunk_id:hit.score for hit in semantic})


def fuse_query_hits(bundles, limit):
    """Equal rank contribution from the original question and its bounded search hints."""
    return _fuse_rankings(bundles,limit,{})


def _fuse_rankings(branches,limit,vector_scores):
    ranks, hits = {}, {}
    for branch in branches:
        for rank, hit in enumerate(branch, 1):
            hits.setdefault(hit.chunk_id, hit)
            ranks[hit.chunk_id] = ranks.get(hit.chunk_id, 0) + 1 / (60 + rank)
    ordered = sorted(hits, key=lambda identity: (-ranks[identity], -vector_scores.get(identity, 0), str(identity)))
    result, seen = [], set()
    for identity in ordered:
        hit = hits[identity]
        content = re.sub(r"\s+", " ", hit.content).strip()
        duplicate_key=(hit.document_id,content)
        if duplicate_key in seen:
            continue
        seen.add(duplicate_key)
        result.append(replace(hit, score=ranks[identity]))
        if len(result) == limit:
            break
    return tuple(result)
