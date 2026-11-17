"""Read-only document tools. Every query retains the ordinary retrieval access filters."""
import json
import re
from dataclasses import dataclass

from sqlalchemy import func
from sqlalchemy.exc import SQLAlchemyError

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.assistant_planner import TurnPlan, planner_payload, normalized_phrase
from app.features.execution.schemas import Message
from app.features.knowledge.postgres_context_retriever import PostgresContextRetriever
from app.features.knowledge.schemas import RetrievalRequest, ContextHit
from app.models import AiContextDocument, AiContextChunk

PARTIAL_SUMMARY_NOTICE = ('Tóm tắt phần tài liệu đã đọc, chưa phải toàn bộ tài liệu. '
    'Bạn có thể chọn một mục cụ thể để tôi giải thích tiếp.\n\n')
PARTIAL_SUMMARY_NOTICE_EN = ('This summarizes only the retrieved portion, not the entire document. '
    'Choose a specific section if you would like me to explain further.\n\n')

def document_first_plan(plan, request, message):
    # Classification is not proof that authorized documents contain no answer.
    # Probe only the allowlist; never ask the LLM for general knowledge.
    if plan.mode == 'OUT_OF_SCOPE' and request.association_document_ids is not None:
        return TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (message,), subject=message[:200])
    return plan


def selected_documents(plan, documents):
    if plan.document_index is not None:
        chosen = next((d for d in documents if d['index'] == plan.document_index), None)
        if chosen is None:
            raise ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE)
        return (chosen['document_id'],)
    return (documents[0]['document_id'],) if len(documents) == 1 else None


def explicit_document_choice(state, documents):
    """Confirm a title/response to our numbered picker without trusting an LLM guess."""
    data=json.loads(state)
    message=normalized_phrase(data.get('current_message',''))
    named=[d for d in documents if normalized_phrase(d.get('title',''))
        and normalized_phrase(d['title']) in message]
    if len(named)==1:
        return (named[0]['document_id'],)
    pending=data.get('state',{}).get('pending_question') or ''
    if pending.startswith(('Bạn muốn tóm tắt tài liệu nào?',
            'Tài liệu của lượt trước không còn trong các nguồn được phép đọc. Bạn muốn chọn tài liệu nào?',
            'Which document would you like summarized?',
            'The previous document is no longer available to read. Which document would you like to choose?')):
        choice=re.fullmatch(r'(?:(?:chon |choose )?(?:tai lieu |so |document |number )?)?(\d+)',message)
        if choice:
            chosen=next((d for d in documents if d['index']==int(choice[1])),None)
            if chosen:return (chosen['document_id'],)
    return None


def retrieval_request(request):
    return RetrievalRequest(tenant_id=request.tenant_id, query='documents',
        source_types=request.source_types, external_source_ids=getattr(request,'external_source_ids',None),
        association_document_ids=request.association_document_ids, top_k=request.top_k)


async def document_catalog(grounded, request):
    database = grounded.execution.database
    query = PostgresContextRetriever(database, grounded.settings).statement(retrieval_request(request), match_only=False)
    query = query.with_only_columns(AiContextDocument.external_document_id, AiContextDocument.title,
        AiContextDocument.source_version).order_by(None).distinct().order_by(AiContextDocument.external_document_id).limit(17)
    try:
        async with database.sessions() as session:
            rows = (await session.execute(query)).all()
    except SQLAlchemyError:
        raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None
    return [{'index': index, 'document_id': identity, 'title': title or 'Tài liệu không có tiêu đề',
        'source_version': version} for index, (identity, title, version) in enumerate(rows, 1)]


async def planning_documents(grounded, request, command, state):
    if request.association_document_ids is None:
        return command, state
    documents = await document_catalog(grounded, request)
    data = json.loads(state)
    # Titles are untrusted source data. IDs stay out of model input.
    data['state']['documents'] = documents[:16]
    data['state']['documents_truncated'] = len(documents) > 16
    state = json.dumps(data, ensure_ascii=False, separators=(',', ':'))
    messages = (*command.messages[:-1], Message(role='user', content=planner_payload(state)))
    if sum(len(m.content) for m in messages) > grounded.settings.conversation_input_max_chars:
        raise ExecutionError(ErrorCode.CONVERSATION_MESSAGE_TOO_LARGE)
    return command.model_copy(update={'messages': messages}), state


def reference_documents(state, documents):
    reference = json.loads(state).get('state', {}).get('grounded_reference', {})
    identities = reference.get('document_ids', [])
    current = {d['document_id'] for d in documents}
    # Historical IDs never restore revoked/expired documents.
    return tuple(x for x in identities if x in current) if identities and set(identities) <= current else ()


async def read_document(grounded, command):
    """Ordered, bounded reading. Caller must label incomplete coverage.

    No synthesized chunk, altered content hash or unverifiable citation.
    """
    database = grounded.execution.database
    request = retrieval_request(command)
    limit = min(command.top_k or grounded.settings.rag_max_top_k, grounded.settings.rag_max_top_k)
    base = PostgresContextRetriever(database, grounded.settings).statement(request, match_only=False).order_by(None).limit(None)
    count_query = base.with_only_columns(func.count()).order_by(None)
    query = base.order_by(AiContextDocument.id, AiContextChunk.chunk_index).limit(limit)
    try:
        async with database.sessions() as session:
            total = await session.scalar(count_query)
            rows = (await session.execute(query)).mappings().all()
    except SQLAlchemyError:
        raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None
    if not rows:
        raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
    return tuple(ContextHit(**row) for row in rows), total


@dataclass(frozen=True)
class SummaryValidator:
    inner: object
    partial: bool
    notice: str = PARTIAL_SUMMARY_NOTICE

    @property
    def failure_code(self):
        return self.inner.failure_code

    @property
    def repair_instruction(self):
        return getattr(self.inner, 'repair_instruction', '')

    def validate(self, value):
        answer = self.inner.validate(value)
        if self.partial:
            return self.notice + answer
        return answer
