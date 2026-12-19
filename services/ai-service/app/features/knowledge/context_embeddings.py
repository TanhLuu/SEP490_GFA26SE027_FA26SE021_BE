"""Model-specific derived vectors; no content or credential logging."""
from hashlib import sha256
from sqlalchemy import select
from sqlalchemy.orm import aliased
from sqlalchemy.dialects.postgresql import insert
from sqlalchemy.exc import SQLAlchemyError

from app.models import AiContextChunk, AiContextDocument, AiContextEmbedding, AiContextSource
from app.features.execution.embeddings import create_embedding_service
from app.core.errors import ErrorCode, ExecutionError
from app.providers.capacity import admitted


def contextual_identity(identity):
    return sha256(f"document-context-1:{identity}".encode()).hexdigest()


def with_context(query):
    """Use the same adjacent passage on upload and on background reconciliation."""
    prior = aliased(AiContextChunk)
    return query.add_columns(AiContextDocument.title, prior.content).outerjoin(prior,
        (prior.document_id == AiContextChunk.document_id) &
        (prior.chunk_index == AiContextChunk.chunk_index - 1))


# A full search pool of long chunks can exceed the model timeout on CPU.
DOCUMENT_EMBEDDING_BATCH = 3


def embedding_text(content, title=None, previous=None):
    """Add retrieval hints only. Never change indexed text, hashes or citation offsets."""
    heading, separator, text = content.partition("\n")
    structured = separator and heading.startswith("[") and heading.endswith("]")
    hints = []
    if title and (not structured or title not in heading):
        hints.append("Tài liệu: " + " ".join(title.split())[:100])
    if structured and previous and previous.startswith(heading + "\n"):
        tail = " ".join(previous.partition("\n")[2].split())[-160:]
        if tail and tail not in text:
            hints.append("Đoạn trước cùng mục: " + tail)
    elif structured and previous and previous.startswith("["):
        parent = previous.partition("\n")[0].rstrip("]").split(" › ")[-1]
        if parent.startswith(("Chương ", "Phần ", "Chapter ", "Part ")) and parent not in heading:
            hints.append("Mục trước: " + parent[:100])
    return "\n".join([*hints, content])


class ContextEmbeddings:
    def __init__(self, database, settings):
        self.database, self.settings = database, settings

    async def store(self, model_id, model_identity, chunks, vectors):
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions.begin() as session:
                for chunk, vector in zip(chunks, vectors, strict=True):
                    await session.execute(insert(AiContextEmbedding).values(chunk_id=chunk, model_id=model_id,
                        model_identity=model_identity, embedding=vector).on_conflict_do_nothing(index_elements=["chunk_id", "model_id", "model_identity"]))
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None

    async def index_document(self, tenant, document):
        from app.features.entitlement.service import require_entitlement
        from app.features.execution.feature_scope import CHAT, ANALYSIS, feature_scope
        feature = None
        async with self.database.sessions() as session:
            for candidate in (CHAT, ANALYSIS):
                try:
                    await require_entitlement(session, tenant, capability=candidate)
                    feature = candidate
                    break
                except ExecutionError as error:
                    if error.code != ErrorCode.ENTITLEMENT_DENIED:
                        raise
            if feature is None:
                return  # Store the source without calling a model; a later authorized query can index it.
            query = select(AiContextChunk.id, AiContextChunk.content).join(AiContextDocument,
                AiContextDocument.id == AiContextChunk.document_id).join(AiContextSource,
                AiContextSource.id == AiContextDocument.source_id).where(
                AiContextSource.tenant_id == tenant, AiContextChunk.document_id == document)
            rows = (await session.execute(with_context(query.add_columns(AiContextSource.source_type))
                .order_by(AiContextChunk.chunk_index))).all()
        contextual = bool(rows and rows[0][2] == self.settings.association_document_source_type)
        chunks = [(key, embedding_text(text, title, previous) if contextual else text)
                  for key, text, _, title, previous in rows]
        batch_size = self.settings.rag_candidate_pool_size
        if contextual:
            batch_size = min(batch_size, DOCUMENT_EMBEDDING_BATCH)
        for start in range(0, len(chunks), batch_size):
            batch = chunks[start:start+batch_size]
            try:
                # Document indexing runs behind the upload; chat requests go first.
                with feature_scope(feature), admitted(tenant, background=True):
                    model, identity, vectors = await create_embedding_service(self.database, self.settings).embed_with_model(
                        tenant, [content for _, content in batch], with_identity=True)
            except ExecutionError as error:
                if error.code == ErrorCode.MODEL_NOT_CONFIGURED:
                    return  # Chat-only policy deliberately retains lexical retrieval.
                raise
            await self.store(model, contextual_identity(identity) if contextual else identity, [chunk for chunk, _ in batch], vectors)
