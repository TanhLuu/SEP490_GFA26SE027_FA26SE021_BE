"""Question-focused exact sentence windows, without changing stored chunks or hashes."""
import math
import re
from collections import Counter
from datetime import date

from app.features.assistant.assistant_grounding import words,body
from app.features.assistant.document_evidence import EvidenceQuote


_GENERAL=set(words('tôi bạn hãy cho hỏi biết cần gì nào ra sao như thế về của và hoặc trong từ '
    'tất cả tài liệu văn bản đã chọn tổng hợp tóm tắt nội dung chính so sánh nêu rõ theo từng nguồn '
    'the a an is are what which how when please selected documents document all compare according '
    'information details give me tell about from in and or'))

_PACKAGE_HEADS = {'hạng', 'gói', 'hang', 'goi', 'tier', 'plan', 'package'}


def _sentence_spans(text):
    spans, start = [], 0
    for match in re.finditer(r'(?<=[.!?;])\s+|\n+', text):
        if match.start() > start:
            spans.append((start, match.start()))
        start = match.end()
    if start < len(text):
        spans.append((start, len(text)))
    return spans


def _package_labels(sentence):
    tokens = list(re.finditer(r'[^\W_]+(?:[-–][^\W_]+)*', sentence))
    labels = {}
    for index, head in enumerate(tokens):
        if head.group().casefold() not in _PACKAGE_HEADS:
            continue
        end = head.end()
        # Read the heading plus its written name, without swallowing the
        # lowercase predicate that follows it.
        for token in tokens[index + 1:index + 5]:
            name = token.group()
            if not sentence[end:token.start()].isspace() or not (name[0].isupper() or name.isdigit()):
                break
            end = token.end()
        if end > head.end():
            written = sentence[head.start():end]
            labels[' '.join(words(written))] = written
    return labels


def _matching_labels(question, labels):
    requested = ' ' + ' '.join(words(question)) + ' '
    return {label for label in labels if f' {label} ' in requested}


def named_package_subject(question, quotes):
    labels = {}
    for quote in quotes:
        labels.update(_package_labels(quote.quote))
    matches = _matching_labels(question, labels)
    return labels[matches.pop()] if len(matches) == 1 else None


def named_package_quotes(hit, question, previous_question=None):
    """Keep verbatim sections for a named package when one hit contains several."""
    text = body(hit.content)
    if re.search(r'\d[.,/:-]\s+\d', text):
        return ()
    labelled = [(start, end, _package_labels(text[start:end])) for start, end in _sentence_spans(text)]
    labels = set().union(*(names for _, _, names in labelled))
    if len(labels) < 2 or any(len(names) > 1 for _, _, names in labelled):
        return ()
    targets = _matching_labels(question, labels)
    if not targets and previous_question:
        targets = _matching_labels(previous_question, labels)
    if len(targets) != 1:
        return ()
    target = targets.pop()
    sections = [text[:next(start for start, _, names in labelled if names)].strip()]
    start, end = None, None
    for left, right, names in labelled:
        if names and target not in names:
            if start is not None:
                sections.append(text[start:end].strip())
                start, end = None, None
        elif target in names or start is not None:
            start = left if start is None else start
            end = right
    if start is not None:
        sections.append(text[start:end].strip())
    if any(0 < len(section) < 24 for section in sections):
        return ()
    return tuple(EvidenceQuote(hit, section) for section in sections if section)


def explicit_package_deadline(question, topic_question, quotes):
    """Recognize one literal, unambiguous deadline for the referenced package."""
    text = ' '.join(words(question))
    if len(quotes) != 1 or not re.fullmatch(
            r'(?:(?:vay|the|con)(?: thi)? )?han (?:dong|thanh toan|nop)'
            r'(?: (?:hoi )?phi)? (?:la )?(?:ngay nao|khi nao|den bao gio)', text):
        return None
    quote = quotes[0]
    subject = named_package_subject(topic_question, quotes)
    if subject is None or len(_package_labels(quote.quote)) != 1:
        return None
    pattern = (r'hạn\s+(?:đóng|thanh toán|nộp)\s+(?:hội\s+)?phí\s+'
               + re.escape(subject) + r'\s+là\s+ngày\s+(\d{1,2}/\d{1,2}/\d{4})[.]?')
    dates = {match[1] for start, end in _sentence_spans(quote.quote)
             if (match := re.fullmatch(pattern, quote.quote[start:end].strip(), flags=re.I))}
    if len(dates) != 1 or dates != set(re.findall(r'\b\d{1,2}/\d{1,2}/\d{4}\b', quote.quote)):
        return None
    try:
        day, month, year = map(int, next(iter(dates)).split('/'))
        date(year, month, day)
    except ValueError:
        return None
    # Return the surrounding package text too, so qualifications remain visible.
    return quote


def focused_quote(hit,question,maximum=700):
    text=body(hit.content)
    # OCR-like spacing inside a number/date is ambiguous. Keep the original
    # chunk for the bounded reader rather than split a numeric token here.
    if re.search(r'\d[.,/:-]\s+\d',text):return None
    wanted=set(words(question))-_GENERAL
    if not wanted:return None
    spans = _sentence_spans(text)
    tokens=[set(words(text[a:b])) for a,b in spans]
    query_tokens=[token for token in words(question) if token not in _GENERAL]
    phrases={pair for pair in zip(query_tokens,query_tokens[1:]) if not any(token.isdigit() for token in pair)}
    counts=Counter(token for group in tokens for token in group)
    weights={token:1+math.log((len(spans)+1)/(counts[token]+1)) for token in wanted}
    def score(index):
        present=tokens[index]&wanted
        # A weak incidental word cannot turn an unrelated source into evidence.
        if len(present)<min(2,len(wanted)):return 0
        sentence=[token for token in words(text[spans[index][0]:spans[index][1]]) if token not in _GENERAL]
        if phrases and not phrases.intersection(zip(sentence,sentence[1:])):return 0
        return sum(weights[token] for token in present)
    if not spans:return None
    index=max(range(len(spans)),key=score)
    if not score(index):return None
    left,right=spans[index]
    if right-left>maximum:return None
    # Whole adjacent sentences retain nearby qualification/negation. No substring
    # cutting inside a sentence, number or table cell to meet the budget.
    for neighbour in (index+1,index-1):
        if not 0<=neighbour<len(spans):continue
        a,b=spans[neighbour]
        if max(right,b)-min(left,a)<=maximum:left,right=min(left,a),max(right,b)
    quote=text[left:right].strip()
    return EvidenceQuote(hit,quote) if len(quote)>=24 else None


def focused_quotes(hits, question, queries=()):
    found=[];per_document={}
    for hit in hits:
        if per_document.get(hit.document_id,0)>=2:continue
        quote=focused_quote(hit,question)
        if quote is None:
            for query in queries:
                if query != question:
                    quote = focused_quote(hit, query)
                    if quote is not None:
                        break
        if quote is not None:
            found.append(quote);per_document[hit.document_id]=per_document.get(hit.document_id,0)+1
    return tuple(found)
