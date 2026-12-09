"""Bounded document reading through ordinary tenant/allowlist/version filters."""
from dataclasses import dataclass
import json
import re

from sqlalchemy import func, or_, select,case
from app.core.errors import ErrorCode, ExecutionError
from app.features.knowledge.postgres_context_retriever import PostgresContextRetriever
from app.features.knowledge.schemas import ContextHit, RetrievalRequest
from app.models import AiContextChunk, AiContextSource
from app.features.execution.schemas import Message
from app.features.assistant.document_read_budget import fits
from app.features.knowledge.retrieval_ranking import fuse_query_hits
from app.features.assistant.assistant_grounding import rank_passages
from app.features.assistant.assistant_grounding import words
from app.features.assistant.document_sections import (
    has_contact_evidence, headings, match_sections, mentions_number, numbered_outline_covers, section_request)


@dataclass(frozen=True)
class ReadPassage:
    hit: ContextHit
    text: str


@dataclass(frozen=True)
class DocumentEvidence:
    hits: tuple[ContextHit, ...]
    total: int
    overview: bool = False
    whole_section: bool = False


def round_robin(groups):
    return [group[index] for index in range(max((len(group) for group in groups),default=0))
        for group in groups if index<len(group)]


def diverse_hits(hits, limit):
    """Preserve rank within each document, giving relevant documents a first slot."""
    groups = {}
    for hit in hits:
        groups.setdefault(hit.document_id, []).append(hit)
    result = []
    for index in range(max((len(group) for group in groups.values()), default=0)):
        for group in groups.values():
            if index < len(group):
                result.append(group[index])
                if len(result) == limit:
                    return tuple(result)
    return tuple(result)


def retrieval_request(command, top_k):
    return RetrievalRequest(tenant_id=command.tenant_id, query=command.retrieval_query,
        source_types=command.source_types, external_source_ids=getattr(command,'external_source_ids',None),
        association_document_ids=command.association_document_ids, top_k=top_k)


async def collect_hits(grounded, command, queries, summary, *, question=None):
    """Compatibility entry point; summaries use the same spread policy as the workflow."""
    maximum = min(grounded.settings.document_read_max_chunks, grounded.settings.rag_max_top_k)
    request = retrieval_request(command, maximum)
    if summary:
        evidence=await collect_document_evidence(grounded,command,queries,True,'SUMMARIZE_DOCUMENT',
            question or command.retrieval_query)
        return evidence.hits,evidence.total
    ranked=await query_hits(grounded,request,queries,question or command.retrieval_query,maximum)
    return diverse_hits(ranked,maximum),len(ranked)


async def query_hits(grounded,request,queries,question,maximum):
    bundles=[]
    for query in list(dict.fromkeys(queries))[:3]:
        bundle = await grounded.retriever.retrieve(request.model_copy(update={'query': query}))
        bundles.append(bundle)
    # Fuse all query rankings fairly. Concatenating them lets the first rewritten
    # query exhaust the chunk budget before the literal question is considered.
    ordered=fuse_query_hits(bundles,3*maximum)
    rankings = [rank_passages(ordered, query, len(ordered))
                for query in dict.fromkeys((question, *queries))]
    return tuple({hit.chunk_id: hit for hit in round_robin(rankings)}.values())


def overview_request(question):
    """A general overview has no subject beyond the selected documents themselves."""
    generic=set(words('tóm tắt tổng hợp nội dung chính khái quát toàn bộ tất cả các tài liệu văn bản '
        'đã đang được chọn giúp tôi bạn hãy cho biết của này những trong từ và một số điểm quan trọng '
        'summary summarize summarise overview main points contents all selected documents document '
        'the these this please give me an of from in important key'))
    # Presentation wording must not turn a generic overview into a new topic.
    normalized = ' '.join(words(question))
    normalized = re.sub(r'\b(?:bang|sang) tieng viet\b', '', normalized)
    return not (set(normalized.split())-generic)


async def spread_overview(database,base,maximum):
    """Window only IDs, then fetch bounded original rows across the whole document."""
    indexed=base.with_only_columns(AiContextChunk.id.label('chunk_id'),AiContextChunk.document_id,
        AiContextChunk.chunk_index,func.ntile(8).over(partition_by=AiContextChunk.document_id,
            order_by=AiContextChunk.chunk_index).label('bucket')).subquery()
    bucket_order=case({1:0,8:1,4:2,6:3,2:4,7:5,3:6,5:7},value=indexed.c.bucket,else_=8)
    # Bucket eight is read backwards so the actual final clause is represented.
    within=case((indexed.c.bucket==8,-indexed.c.chunk_index),else_=indexed.c.chunk_index)
    sampled=select(indexed.c.chunk_id,indexed.c.document_id,bucket_order.label('priority'),
        func.row_number().over(partition_by=(indexed.c.document_id,indexed.c.bucket),order_by=within).label('offset')).subquery()
    picked=select(sampled).order_by(sampled.c.offset,sampled.c.priority,sampled.c.document_id).limit(maximum).subquery()
    statement=base.join(picked,AiContextChunk.id==picked.c.chunk_id).order_by(
        picked.c.offset,picked.c.priority,picked.c.document_id)
    async with database.sessions() as session:
        rows=(await session.execute(statement)).mappings().all()
    return tuple(ContextHit(**row) for row in rows)


async def read_sections(grounded, base, sections, maximum):
    # Use the same authority/active-version filters as full document reading.
    allowed_sections = [
        (AiContextChunk.document_id == section.document_id) & or_(
            AiContextChunk.content.startswith(section.path + ']\n', autoescape=True),
            AiContextChunk.content.startswith(section.path + ' › ', autoescape=True))
        for section in sections
    ]
    order = func.row_number().over(partition_by=AiContextChunk.document_id, order_by=AiContextChunk.chunk_index)
    statement = (base.where(or_(*allowed_sections))
        .add_columns(func.count().over().label('section_total'))
        .order_by(order, AiContextChunk.document_id).limit(maximum))
    async with grounded.execution.database.sessions() as session:
        rows = (await session.execute(statement)).mappings().all()
    hits = tuple(ContextHit(**{key: value for key, value in row.items() if key != 'section_total'}) for row in rows)
    return hits, rows[0]['section_total'] if rows else 0


async def section_evidence(grounded, base, lookup, maximum):
    # Resolve against the full authorized outline instead of guessing from top-k hits.
    statement = base.with_only_columns(
        base.selected_columns.document_id, base.selected_columns.title,
        func.split_part(AiContextChunk.content, '\n', 1).label('header')).distinct()
    async with grounded.execution.database.sessions() as session:
        rows = (await session.execute(statement)).mappings().all()
    outline = headings(rows)
    sections = match_sections(lookup, outline)
    if sections:
        hits, total = await read_sections(grounded, base, sections, maximum)
        if not lookup.contact or has_contact_evidence(hits):
            return hits, total
    documents = {row['document_id'] for row in rows}
    if numbered_outline_covers(outline, documents, lookup.numbered):
        return (), 0
    return None


async def collect_document_evidence(grounded,command,queries,summary,operation,question):
    """Focused questions search each selected document; overviews span all sections."""
    maximum=min(grounded.settings.document_read_max_chunks,grounded.settings.rag_max_top_k)
    request=retrieval_request(command,maximum)
    exhaustive=summary and overview_request(question)
    allowed=tuple(dict.fromkeys(command.association_document_ids or ()))
    lookup = section_request(question) if allowed and not exhaustive else None
    base=None;total=None
    if summary or operation=='COMPARE' or lookup:
        base=PostgresContextRetriever(grounded.execution.database,grounded.settings).statement(
            request,match_only=False).order_by(None).limit(None)
    if lookup:
        scoped = await section_evidence(grounded, base, lookup, maximum)
        if scoped is not None:
            hits, total = scoped
            return DocumentEvidence(hits, total, whole_section=not lookup.contact)
    if summary or operation=='COMPARE':
        async with grounded.execution.database.sessions() as session:
            total=await session.scalar(base.with_only_columns(func.count()))
    if exhaustive:
        return DocumentEvidence(await spread_overview(grounded.execution.database,base,maximum),total,overview=True)
    # Explicit selections are already capped at five by the API. A broad platform
    # allowlist still uses the normal global search instead of N unbounded calls.
    scopes=[(identity,) for identity in allowed] if 1<len(allowed)<=5 else [allowed or None]
    ranked_groups=[]
    for scope in scopes:
        local=request.model_copy(update={'association_document_ids':scope,
            'top_k':min(maximum,max(2,(maximum+len(scopes)-1)//len(scopes)))})
        ranked_groups.append(await query_hits(grounded,local,queries,question,maximum))
    ranked=diverse_hits(tuple(round_robin(ranked_groups)),maximum)
    if lookup and lookup.numbered:
        # Legacy/plain text can lack an outline. Require evidence that actually
        # names the requested numbers before using the text as source material.
        hits = tuple(hit for hit in ranked if any(mentions_number(hit.content, number) for number in lookup.numbered))
        if not all(any(mentions_number(hit.content, number) for hit in hits) for number in lookup.numbered):
            return DocumentEvidence((), 0)
        return DocumentEvidence(hits, len(hits))
    # Adjacent clauses can contain exceptions or table context. They are fetched
    # with the same tenant/active/allowlist/version filters, never by an unscoped ID.
    if ranked:
        conditions=[(AiContextChunk.document_id==hit.document_id) & AiContextChunk.chunk_index.in_(
            (hit.chunk_index-1,hit.chunk_index+1)) for hit in ranked]
        adjacent=PostgresContextRetriever(grounded.execution.database,grounded.settings).statement(
            request,match_only=False).order_by(None).limit(None).where(or_(*conditions))
        async with grounded.execution.database.sessions() as session:
            rows=(await session.execute(adjacent)).mappings().all()
        neighbours={(row['document_id'],row['chunk_index']):ContextHit(**row) for row in rows}
        expanded=[];seen=set()
        for hit in ranked:
            for candidate in (hit,neighbours.get((hit.document_id,hit.chunk_index+1)),
                    neighbours.get((hit.document_id,hit.chunk_index-1))):
                if candidate is not None and candidate.chunk_id not in seen:
                    seen.add(candidate.chunk_id);expanded.append(candidate)
        ranked=diverse_hits(expanded,maximum)
    return DocumentEvidence(ranked,total if total is not None else len(ranked))


def read_messages(question, passages, language, instruction):
    payload = dict(question=question, language=language,
        sources=[dict(source=i, title=p.hit.title, content=p.text) for i,p in enumerate(passages,1)])
    return (Message(role='system',content=instruction),
            Message(role='user',content=json.dumps(payload,ensure_ascii=False)))


def reading_batches(hits, question, language, instruction, settings, window):
    batches, current = [], []
    for hit in hits:
        # Split a large stored chunk into exact contiguous slices, retaining the
        # original chunk identity/hash. No synthetic ContextHit is constructed.
        start = 0
        while start < len(hit.content):
            low, high = start+1, len(hit.content)
            end = start
            while low <= high:
                middle = (low+high)//2
                candidate = ReadPassage(hit,hit.content[start:middle])
                messages = read_messages(question,(*current,candidate),language,instruction)
                if (sum(len(p.text) for p in (*current,candidate)) <= settings.assistant_context_max_chars
                        and fits(messages,window,settings.document_read_output_tokens)):
                    end=middle;low=middle+1
                else:high=middle-1
            if end == start or (current and end-start < min(256,len(hit.content)-start)):
                if current:
                    batches.append(tuple(current));current=[];continue
                raise ExecutionError(ErrorCode.CONVERSATION_MESSAGE_TOO_LARGE)
            if end < len(hit.content):
                split=hit.content.rfind('\n',start+max(1,(end-start)//2),end)
                if split>start:end=split+1
            current.append(ReadPassage(hit,hit.content[start:end]));start=end
            if start < len(hit.content) or len(current) >= 2:
                batches.append(tuple(current));current=[]
    if current:batches.append(tuple(current))
    return tuple(batches)


def balanced_reading_batches(hits,question,language,instruction,settings,window):
    documents={}
    for hit in hits:documents.setdefault(hit.document_id,[]).append(hit)
    return tuple(round_robin([reading_batches(group,question,language,instruction,settings,window)
        for group in documents.values()]))


async def verify_hits(session, grounded, command, hits, *, lock=False):
    if not hits:return False
    identities={hit.chunk_id for hit in hits}
    if lock:
        await session.execute(select(AiContextSource.id).where(
            AiContextSource.tenant_id==command.tenant_id).order_by(AiContextSource.id).with_for_update(read=True))
    statement=PostgresContextRetriever(grounded.execution.database,grounded.settings).statement(
        retrieval_request(command,1),match_only=False).order_by(None).limit(None).where(AiContextChunk.id.in_(identities))
    rows=(await session.execute(statement)).mappings().all()
    actual={(row['chunk_id'],row['source_version'],row['content_sha256']) for row in rows}
    return actual=={(hit.chunk_id,hit.source_version,hit.content_sha256) for hit in hits}
