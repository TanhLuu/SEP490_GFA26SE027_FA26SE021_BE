"""Read-only document tools. Every query retains the ordinary retrieval access filters."""
import json
import re

from sqlalchemy.exc import SQLAlchemyError

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.assistant_planner import planner_payload, normalized_phrase
from app.features.execution.schemas import Message
from app.features.knowledge.postgres_context_retriever import PostgresContextRetriever
from app.features.knowledge.schemas import RetrievalRequest
from app.models import AiContextDocument
from app.features.assistant.assistant_scope import CLARIFICATION_HEADS


def overview_plan(state, selected_ids=None):
    """A literal whole-document summary needs no model to rediscover its intent.

    Only generic overview requests qualify, or the name of documents of the catalog. Named topics, negation and
    follow-ups still use semantic planning. The catalog never expands the caller's allowlist.
    """
    from app.features.assistant.assistant_planner import TurnPlan
    from app.features.assistant.document_reading import titled_documents, summary_request
    data = json.loads(state)
    message = data['current_message']
    documents = data['state'].get('documents', [])
    if not documents or len(message) > 200:
        return None
    if not summary_request(message):
        named = titled_documents(message, {document['index']: document['title'] for document in documents})
        return TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (message,), subject=message, operation='SUMMARIZE_DOCUMENT',
                        document_scope='SEARCH', document_indices=named) if named else None
    if len(documents) != 1 and not selected_ids and not all_documents_requested(message):
        return None
    return TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (message,), subject=message,
        operation='SUMMARIZE_DOCUMENT', document_scope='ALL')


def selected_documents(plan, documents):
    if plan.document_scope == 'ALL':
        return tuple(d['document_id'] for d in documents)
    if plan.document_indices:
        chosen = [d for d in documents if d['index'] in plan.document_indices]
        if len(chosen) != len(plan.document_indices):
            raise ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE)
        return tuple(d['document_id'] for d in chosen)
    return (documents[0]['document_id'],) if len(documents) == 1 else None


def all_documents_requested(message):
    text=normalized_phrase(message)
    if re.search(r'\b(?:khong|dung|ngoai tru|tru|not|except|excluding|exclude|only|chi)\b',text):return False
    return bool(re.search(r'\b(?:tat ca|toan bo)(?: cac)? (?:tai lieu|van ban)\b'
        r'|\b(?:all|every)(?: (?:the|selected|available|these))? documents?\b',text))


def explicit_document_choice(state, documents):
    """Confirm a title/response to our numbered picker without trusting an LLM guess."""
    data=json.loads(state)
    message=normalized_phrase(data.get('current_message',''))
    # A title can also be one of several topics (e.g. a course or an activity).
    # Only explicit source wording should narrow a compound lookup.
    compound = " va " in message and not re.search(
        r"\b(?:theo|trong|tu|chi|dua tren) (?:cac )?(?:tai lieu|van ban|bao cao|tep|sach)\b", message)
    named = []
    for document in documents:
        title = normalized_phrase(document.get("title", ""))
        if not title or f" {title} " not in f" {message} ":
            continue
        if compound and " va " in f" {message.replace(title, '')} ":
            continue
        named.append(document)
    if named:
        return tuple(d['document_id'] for d in named)
    pending=data.get('state',{}).get('pending_question') or ''
    if pending.startswith(CLARIFICATION_HEADS + ('Bạn muốn tóm tắt tài liệu nào?',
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
