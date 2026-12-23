"""Bounded document reading through ordinary tenant/allowlist/version filters."""
from dataclasses import dataclass
from functools import cached_property
import json
import re

from sqlalchemy import func, or_, select
from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.admission import search_batch
from app.features.knowledge.postgres_context_retriever import PostgresContextRetriever
from app.features.knowledge.schemas import ContextHit, RetrievalRequest
from app.models import AiContextChunk, AiContextSource
from app.features.execution.schemas import Message
from app.features.assistant.document_read_budget import context_window, fits
from app.features.assistant.document_synthesis import section_limit
from app.features.assistant.measurement_evidence import conflicting_measurement
from app.features.assistant.location_measures import comparison
from app.features.assistant.requested_fact import missing_fact
from app.features.assistant.prose_evidence import read_prose
from app.features.assistant.bilingual_fields import bilingual_fields
from app.features.assistant.compound_evidence import paired_fields, compound_passages, multilingual_passages, multipart, rerank, subquestions
from app.features.knowledge.retrieval_ranking import fuse_query_hits
from app.features.assistant.assistant_grounding import body, rank_passages, words
from app.features.assistant.document_sections import (
    has_contact_evidence, headings, match_sections, mentions_number, numbered_outline_covers, section_request)
from app.features.assistant.policy_evidence import current_event_question
from app.features.assistant.lookup_evidence import (
    duration_record, numbered_explanation, parallel_record, field_question, inventory_passages, lookup_evidence, missing_inventory_topic, missing_record_code,
    missing_requested_field)
from app.features.assistant.reference_evidence import field_passages, reference_passages
from app.features.assistant.attribute_evidence import exact_attributes
from app.features.assistant.table_evidence import measurement_row, parallel_measurements, person_passages, roster_request, table_passages


@dataclass(frozen=True)
class ReadPassage:
    hit: ContextHit
    text: str


@dataclass(frozen=True)
class ExactMatches:
    """Reuse exact matches only within this request and this ordering of authorized hits."""
    hits: tuple[ContextHit, ...]
    question: str
    topic_question: str | None
    citation_limit: int

    @cached_property
    def references(self):
        count = len({hit.document_id for hit in self.hits})
        return reference_passages(self.hits, self.question,
                                  cell_limit=min(section_limit(count), self.citation_limit))

    @cached_property
    def fields(self):
        return field_passages(self.hits, self.question) or (
            exact_attributes(self.hits, self.question) if not self.topic_question else ())

    @cached_property
    def explanation(self):
        if not self.topic_question:
            return parallel_record(self.hits, numbered_explanation(self.question))

    @cached_property
    def durations(self):
        return duration_record(self.hits, self.question) if not self.topic_question else ()

    @cached_property
    def inventory(self):
        if self.topic_question:
            return ()
        count = len({hit.document_id for hit in self.hits})
        return inventory_passages(self.hits, self.question, min(section_limit(count), self.citation_limit))

    @cached_property
    def table(self):
        return table_passages(self.hits, self.question, self.topic_question)

    @cached_property
    def lookup(self):
        return lookup_evidence(self.hits, self.question, min(6, self.citation_limit))


@dataclass(frozen=True)
class DocumentEvidence:
    hits: tuple[ContextHit, ...]
    total: int
    overview: bool = False
    whole_section: bool = False
    matches: ExactMatches | None = None
    compound: tuple = ()
    partial_review: bool = False
    joint_answer: bool = False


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


async def query_hits(grounded,request,queries,question,maximum, **options):
    bundles=[]
    for query in list(dict.fromkeys(queries))[:3]:
        bundle = await grounded.retriever.retrieve(request.model_copy(update={'query': query}), **options)
        bundles.append(bundle)
    # Fuse all query rankings fairly. Concatenating them lets the first rewritten
    # query exhaust the chunk budget before the literal question is considered.
    ordered=fuse_query_hits(bundles,3*maximum)
    rankings = [rank_passages(ordered, query, len(ordered))
                for query in dict.fromkeys((question, *queries, *subquestions(question)))]
    return tuple({hit.chunk_id: hit for hit in round_robin(rankings)}.values())


def overview_request(question):
    """A general overview has no subject beyond the selected documents themselves."""
    generic=set(words('tóm tắt tổng hợp nội dung chính khái quát toàn bộ đầy đủ tất cả các tài liệu văn bản '
        'đã đang được chọn giúp tôi bạn hãy cho biết của này những trong từ và một số điểm quan trọng '
        'summary summarize summarise overview main points contents all selected documents document '
        'the these this please give me an of from in important key'))
    # Presentation wording must not turn a generic overview into a new topic.
    normalized = ' '.join(words(question))
    normalized = re.sub(r'\b(?:bang|sang) tieng viet\b', '', normalized)
    return not (set(normalized.split())-generic)


async def document_hits(database, base):
    statement = base.order_by(AiContextChunk.document_id, AiContextChunk.chunk_index)
    async with database.sessions() as session:
        rows = (await session.execute(statement)).mappings().all()
    return tuple(ContextHit(**row) for row in rows)


async def read_sections(grounded, base, sections):
    # Use the same authority/active-version filters as full document reading.
    allowed_sections = [
        (AiContextChunk.document_id == section.document_id) & or_(
            AiContextChunk.content.startswith(section.path + ']\n', autoescape=True),
            AiContextChunk.content.startswith(section.path + ' › ', autoescape=True))
        for section in sections
    ]
    return await document_hits(grounded.execution.database, base.where(or_(*allowed_sections)))


async def section_evidence(grounded, base, lookup):
    # Resolve against the full authorized outline instead of guessing from top-k hits.
    statement = base.with_only_columns(
        base.selected_columns.document_id, base.selected_columns.title,
        func.split_part(AiContextChunk.content, '\n', 1).label('header')).distinct()
    async with grounded.execution.database.sessions() as session:
        rows = (await session.execute(statement)).mappings().all()
    outline = headings(rows)
    sections = match_sections(lookup, outline)
    if sections:
        hits = await read_sections(grounded, base, sections)
        if not lookup.contact or has_contact_evidence(hits):
            return hits
    documents = {row['document_id'] for row in rows}
    if numbered_outline_covers(outline, documents, lookup.numbered):
        return ()
    return None


def named_overview(question, hits):
    """A request naming exactly one full title covers all sections of that document."""
    if not hits or len({hit.document_id for hit in hits}) != 1:
        return False
    title = ' '.join(words(hits[0].title or ''))
    query = ' '.join(words(question))
    return bool(title and re.fullmatch(
        r'(?:hay )?tom tat (?:noi dung (?:chinh )?(?:cua )?)?(?:tai lieu )?' + re.escape(title), query))


def without_repeated_titles(hits):
    """A standalone cover title is already available in the citation metadata."""
    content = {h.document_id for h in hits if body(h.content) != h.title}
    return tuple(h for h in hits if h.document_id not in content or body(h.content) != h.title)


async def collect_document_evidence(grounded,command,queries,summary,operation,question,topic_question=None, *, recalled=None):
    """Read every chunk in scope. Ranking sets the order for focused questions."""
    maximum = min(grounded.settings.document_read_max_chunks, grounded.settings.rag_max_top_k)
    request = retrieval_request(command, maximum)
    overview = (summary or operation == 'SUMMARIZE_DOCUMENT') and overview_request(question)
    allowed = tuple(dict.fromkeys(command.association_document_ids or ()))
    lookup = section_request(question) if allowed and not overview else None
    database = grounded.execution.database
    base = PostgresContextRetriever(database, grounded.settings).statement(
        request, match_only=False).order_by(None).limit(None)
    if lookup:
        scoped = await section_evidence(grounded, base, lookup)
        if scoped is not None:
            return DocumentEvidence(scoped, len(scoped), whole_section=not lookup.contact)
    hits = await document_hits(database, base)
    if recalled and len(allowed) == 1 and not lookup and not summary and operation == 'ANSWER':
        from app.features.assistant.document_evidence import EvidenceQuote
        from app.features.assistant.compound_evidence import paragraphs
        identity, version, excerpt = recalled
        for hit in hits:
            if hit.external_document_id != identity or hit.source_version != version:
                continue
            for raw, display in paragraphs(hit):
                if raw == excerpt and raw in body(hit.content):
                    return DocumentEvidence(hits, len(hits), compound=((EvidenceQuote(hit, raw), display),))
    if not lookup and len(hits) > 1:
        hits = without_repeated_titles(hits)
    if not lookup and (summary or operation in {'SUMMARIZE_DOCUMENT', 'SUMMARIZE_SECTION'}):
        overview = overview or named_overview(question, hits)
    if (not summary and not lookup and not topic_question and operation in {'ANSWER', 'COMPARE'}
            and 1 < len(allowed) <= grounded.settings.document_read_max_citations
            and not current_event_question(question)):
        rows = parallel_measurements(hits, question, allowed)
        if rows:
            return DocumentEvidence(hits, len(hits), compound=rows)
    if not summary and not lookup and not topic_question and operation == 'ANSWER' and not current_event_question(question):
        if len(allowed) == 1:
            row = measurement_row(hits, question)
            if row:
                return DocumentEvidence(hits, len(hits), compound=row)
        person = person_passages(hits, question)
        if person:
            return DocumentEvidence(hits, len(hits), compound=person)
        fields = bilingual_fields(hits, question, grounded.settings.document_read_max_citations)
        if fields:
            return DocumentEvidence(hits, len(hits), compound=fields)
    if not summary and not topic_question and operation == 'ANSWER' and missing_fact(question, hits):
        return DocumentEvidence((), 0)
    if (allowed and not summary and not topic_question and not lookup and operation in {'ANSWER', 'EXPLAIN'}
            and not current_event_question(question) and not roster_request(question)):
        from app.features.assistant.structured_reading import answer_structured, structured_quotes, translate_structured
        quotes = await search_batch(database, command.tenant_id,
                                    structured_quotes(grounded, command, request, question, hits))
        if quotes:
            try:
                rows = await answer_structured(grounded, command, question, quotes)
                if rows:
                    return DocumentEvidence(hits, len(hits), compound=rows, joint_answer=True)
            except ExecutionError as error:
                if error.code not in {ErrorCode.CONTEXT_NOT_FOUND, ErrorCode.ASSISTANT_INVALID_RESPONSE,
                                      ErrorCode.OUTPUT_TRUNCATED}:
                    raise
            # Never turn a failed relevance check into an unreviewed literal lookup.
            try:
                rows = await translate_structured(grounded, command, question, quotes)
            except ExecutionError as error:
                if error.code not in {ErrorCode.CONTEXT_NOT_FOUND, ErrorCode.ASSISTANT_INVALID_RESPONSE,
                                      ErrorCode.OUTPUT_TRUNCATED}:
                    raise
                rows = ()
            return DocumentEvidence(hits, len(hits), compound=rows) if rows else DocumentEvidence((), 0)
    if (not lookup and not current_event_question(question)
            and (not topic_question or (len(allowed) == 1 and paired_fields(question)))):
        passages = compound_passages(hits, question, grounded.settings.document_read_max_citations)
        if multipart(question) and len(hits) >= 4:
            try:
                window = await context_window(grounded.execution, command)
                if passages:
                    passages = await rerank(grounded.execution, command, question, passages, window)
                else:
                    reviewed = await multilingual_passages(grounded.execution, command, hits, question,
                        window, grounded.settings.document_read_max_citations)
                    if reviewed:
                        return DocumentEvidence(hits, len(hits), overview=overview,
                                                compound=reviewed.rows, partial_review=reviewed.partial)
            except ExecutionError as error:
                passages = ()
                if error.code not in {ErrorCode.ASSISTANT_INVALID_RESPONSE, ErrorCode.OUTPUT_TRUNCATED}:
                    raise
        if passages:
            return DocumentEvidence(hits, len(hits), overview=overview, compound=passages)
    if overview or not hits or current_event_question(question):
        return DocumentEvidence(hits, len(hits), overview=overview)
    if comparison(question):
        return DocumentEvidence(hits, len(hits))
    if lookup and lookup.numbered:
        # Legacy plain text lacks an outline. Search its entire authorized scope
        # for the requested article numbers before publishing any evidence.
        matching = tuple(hit for hit in hits if any(mentions_number(hit.content, number) for number in lookup.numbered))
        if not all(any(mentions_number(hit.content, number) for hit in matching) for number in lookup.numbered):
            return DocumentEvidence((), 0)
        return DocumentEvidence(matching, len(matching))
    matches = None
    if operation in {'ANSWER', 'EXPLAIN'} and allowed and not summary:
        if (operation == 'ANSWER' and not lookup and not topic_question
                and tuple(queries) == (question,)
                and (missing_record_code(hits, question) or missing_inventory_topic(hits, question))):
            return DocumentEvidence((), 0)
        if (operation == 'ANSWER' and not lookup and not topic_question
                and missing_requested_field(hits, question)):
            return DocumentEvidence((), 0)
        if conflicting_measurement(hits, question):
            return DocumentEvidence((), 0)
        matches = ExactMatches(hits, question, topic_question, grounded.settings.document_read_max_citations)
        if operation == "EXPLAIN" and matches.explanation:
            return DocumentEvidence(hits, len(hits), matches=matches)
        if matches.durations or matches.references or matches.fields or matches.inventory or (roster_request(question) and matches.table):
            return DocumentEvidence(hits, len(hits), matches=matches)
        if operation == 'ANSWER' and len(hits) > 8 and (
                (len(allowed) == 1 and matches.table) or (field_question(question) and matches.lookup[0])):
            return DocumentEvidence(hits, len(hits), matches=matches)
    # Explicit selections are already capped at five by the API. A broad platform
    # allowlist still uses the normal global search instead of N unbounded calls.
    scopes=[(identity,) for identity in allowed] if 1<len(allowed)<=5 else [allowed or None]
    # One vector per query within this read. Each document still uses its own
    # authorization, lexical search, vector comparison and result quota.
    from app.features.knowledge.hybrid_context_retriever import HybridContextRetriever
    options = {"query_vectors": {}} if len(scopes) > 1 and isinstance(grounded.retriever, HybridContextRetriever) else {}
    ranked_groups=[]
    for scope in scopes:
        local=request.model_copy(update={'association_document_ids':scope,
            'top_k':min(maximum,max(2,(maximum+len(scopes)-1)//len(scopes)))})
        ranked_groups.append(await query_hits(grounded,local,queries,question,maximum, **options))
    ranked = diverse_hits(tuple(round_robin(ranked_groups)), maximum)
    available = {hit.chunk_id: hit for hit in hits}
    neighbours = {(hit.document_id, hit.chunk_index): hit for hit in hits}
    ordered = {}
    for suggestion in ranked:
        hit = available.get(suggestion.chunk_id)
        if hit is None:
            continue
        # Adjacent clauses can contain exceptions and table headers.
        for candidate in (hit, neighbours.get((hit.document_id, hit.chunk_index + 1)),
                          neighbours.get((hit.document_id, hit.chunk_index - 1))):
            if candidate is not None:
                ordered.setdefault(candidate.chunk_id, candidate)
    for hit in hits:
        ordered.setdefault(hit.chunk_id, hit)
    if (len(allowed) == 1 and not lookup and not summary and not topic_question
            and operation in {'ANSWER', 'EXPLAIN'} and not current_event_question(question) and len(hits) > 1):
        try:
            rows = await read_prose(grounded.execution, command, tuple(ordered.values()), question,
                                    grounded.settings.document_read_max_citations)
            if rows:
                return DocumentEvidence(tuple(ordered.values()), len(hits), compound=rows)
        except ExecutionError as error:
            if error.code not in {ErrorCode.CONTEXT_NOT_FOUND, ErrorCode.ASSISTANT_INVALID_RESPONSE,
                                  ErrorCode.OUTPUT_TRUNCATED}:
                raise
    # Ranking can break ties differently. Reuse only when the source order is unchanged.
    if matches and tuple(ordered) == tuple(hit.chunk_id for hit in hits):
        return DocumentEvidence(hits, len(hits), matches=matches)
    return DocumentEvidence(tuple(ordered.values()), len(hits))


def read_messages(question, passages, language, instruction):
    payload = dict(question=question, language=language,
        sources=[dict(source=i, title=p.hit.title, content=p.text) for i,p in enumerate(passages,1)])
    return (Message(role='system',content=instruction),
            Message(role='user',content=json.dumps(payload,ensure_ascii=False)))


def reading_batches(hits, question, language, instruction, settings, window, *, packed=False):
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
            if start < len(hit.content) or (not packed and len(current) >= 2):
                batches.append(tuple(current));current=[]
    if current:batches.append(tuple(current))
    return tuple(batches)


def balanced_reading_batches(hits,question,language,instruction,settings,window,*,packed=False):
    documents={}
    for hit in hits:documents.setdefault(hit.document_id,[]).append(hit)
    return tuple(round_robin([reading_batches(group,question,language,instruction,settings,window,packed=packed)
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
