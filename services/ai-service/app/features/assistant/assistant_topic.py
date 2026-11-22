"""Source-backed discourse labels in existing message JSON; never factual memory."""
import re
from dataclasses import asdict
from difflib import SequenceMatcher

from app.features.execution.schemas import ContextCitation, DocumentReadCoverage
from app.features.assistant.assistant_planner import normalized_phrase


TOPIC_KEY = '_assistant_topic'
READING_KEY = '_assistant_reading'


def quoted_topic(text, title):
    """Keep an actual common phrase, excluding unrelated document-code suffixes."""
    if not title or not text:
        return None
    spans = list(re.finditer(r'[^\W_]+', title))
    tokens = [normalized_phrase(s.group()) for s in spans]
    match = SequenceMatcher(None, tokens, normalized_phrase(text).split(), autojunk=False).find_longest_match()
    if match.size < 3:
        return None
    value = title[spans[match.a].start():spans[match.a + match.size - 1].end()]
    return value if len(value) <= 200 else None


def citation_records(citations, content, subject=None, coverage=None):
    records = []
    for citation in citations:
        value = asdict(citation)
        title = citation.title or ''
        # A resolved subject can carry the label when this answer omits its
        # name. It must still quote this exact source, never another document.
        label = quoted_topic(subject or '', title) or quoted_topic(content, title)
        if label:
            value[TOPIC_KEY] = label
        records.append(value)
    if records and coverage is not None:
        records[0][READING_KEY] = asdict(coverage)
    return records


def public_citation(value):
    # Strip only our reserved storage field. Unexpected fields still fail the
    # public dataclass contract instead of silently changing replay semantics.
    return ContextCitation(**{k: v for k, v in value.items() if k not in {TOPIC_KEY, READING_KEY}})


def stored_topic(value):
    label, title = value.get(TOPIC_KEY), value.get('title')
    if (isinstance(label, str) and isinstance(title, str) and label
            and len(label) <= 200 and len(normalized_phrase(label).split()) >= 3
            and normalized_phrase(label) in normalized_phrase(title)):
        return label
    return None


def stored_coverage(records):
    value = records[0].get(READING_KEY) if records else None
    return DocumentReadCoverage(**value) if isinstance(value, dict) else None
