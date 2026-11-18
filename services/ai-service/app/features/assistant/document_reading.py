"""Bounded document reading through ordinary tenant/allowlist/version filters."""
from dataclasses import dataclass
import json

from sqlalchemy import func, select
from app.core.errors import ErrorCode, ExecutionError
from app.features.knowledge.postgres_context_retriever import PostgresContextRetriever
from app.features.knowledge.schemas import ContextHit, RetrievalRequest
from app.models import AiContextChunk, AiContextDocument, AiContextSource
from app.features.execution.schemas import Message
from app.features.assistant.document_read_budget import fits


@dataclass(frozen=True)
class ReadPassage:
    hit: ContextHit
    text: str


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


async def collect_hits(grounded, command, queries, summary):
    maximum = min(grounded.settings.document_read_max_chunks, grounded.settings.rag_max_top_k)
    request = retrieval_request(command, maximum)
    if summary:
        base = PostgresContextRetriever(grounded.execution.database, grounded.settings).statement(
            request, match_only=False).order_by(None).limit(None)
        async with grounded.execution.database.sessions() as session:
            total = await session.scalar(base.with_only_columns(func.count()))
            rows = (await session.execute(base.order_by(AiContextChunk.chunk_index,
                AiContextDocument.external_document_id).limit(maximum))).mappings().all()
        return tuple(ContextHit(**row) for row in rows), total
    hits, seen = [], set()
    for query in queries:
        bundle = await grounded.retriever.retrieve(request.model_copy(update={'query': query}))
        for hit in bundle:
            if hit.chunk_id not in seen:
                hits.append(hit); seen.add(hit.chunk_id)
    return diverse_hits(hits, maximum), len(hits)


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
