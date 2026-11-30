"""Question-focused exact sentence windows, without changing stored chunks or hashes."""
import math
import re
from collections import Counter

from app.features.assistant.assistant_grounding import words,body
from app.features.assistant.document_evidence import EvidenceQuote


_GENERAL=set(words('tôi bạn hãy cho hỏi biết cần gì nào ra sao như thế về của và hoặc trong từ '
    'tất cả tài liệu văn bản đã chọn tổng hợp tóm tắt nội dung chính so sánh nêu rõ theo từng nguồn '
    'the a an is are what which how when please selected documents document all compare according '
    'information details give me tell about from in and or'))


def focused_quote(hit,question,maximum=700):
    text=body(hit.content)
    # OCR-like spacing inside a number/date is ambiguous. Keep the original
    # chunk for the bounded reader rather than split a numeric token here.
    if re.search(r'\d[.,/:-]\s+\d',text):return None
    wanted=set(words(question))-_GENERAL
    if not wanted:return None
    spans=[];start=0
    for match in re.finditer(r'(?<=[.!?;])\s+|\n+',text):
        if match.start()>start:spans.append((start,match.start()))
        start=match.end()
    if start<len(text):spans.append((start,len(text)))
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


def focused_quotes(hits,question):
    found=[];per_document={}
    for hit in hits:
        if per_document.get(hit.document_id,0)>=2:continue
        quote=focused_quote(hit,question)
        if quote is not None:
            found.append(quote);per_document[hit.document_id]=per_document.get(hit.document_id,0)+1
    return tuple(found)
