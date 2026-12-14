"""What a cached AI answer depends on: usable tenant context, business rights and the shared models.

A cached answer is reused only while every input it was built from is unchanged, so any document, chunk, source,
model or business-policy change produces a different fingerprint. Only identities, versions and hashes are read.
"""
from sqlalchemy import or_, select, func, literal
from sqlalchemy.dialects.postgresql import aggregate_order_by

from app.db.base import utc_now
from app.models import AiContextChunk, AiContextDocument, AiContextSource, AiModel, AiProvider

MAX_MANIFEST_CHUNKS = 4096


def as_text(rows):
    return [{key: str(value) if value is not None else None for key, value in row.items()} for row in rows]


async def model_manifest(session, entitlement, *, required_kind='CHAT', settings=None):
    """Fingerprint the shared selected model and the tenant's purchased business rights."""
    from app.core.config import Settings
    settings = settings or Settings()
    from app.providers.model_selector import choose_model, runtime_models
    rows = (await session.execute(select(AiModel, AiProvider)
        .join(AiProvider, AiModel.provider_id == AiProvider.id).where(AiModel.model_kind == required_kind))).all()
    model, provider = choose_model(rows, required_kind, settings, await runtime_models(session))
    models = [dict(provider=provider.code, model=model.code, provider_updated=provider.updated_at,
        model_updated=model.updated_at, provider_enabled=provider.is_enabled, model_enabled=model.is_enabled,
        base_url=provider.base_url, model_kind=model.model_kind, provider_model_name=model.provider_model_name,
        context_window=model.context_window, max_output_tokens=model.max_output_tokens)]
    from app.features.execution.feature_scope import current_feature
    return dict(feature=current_feature(), models=as_text(models), policy=dict(subscription=str(entitlement.source_subscription_id),
        plan=str(entitlement.source_plan_version_id), limits=entitlement.ai_usage_limits))


async def context_manifest(session, tenant_id, source_types, external_source_ids, *, excluded_source_type=None, document_level=False):
    """Active, unexpired chunks the retriever may use; None when there are none or too many to fingerprint."""
    metadata = select(AiContextSource.id.label('source_id'), AiContextSource.source_type,
        AiContextSource.external_source_id, AiContextSource.updated_at.label('source_updated'),
        AiContextDocument.id.label('document_id'), AiContextDocument.source_version,
        AiContextDocument.external_document_id, AiContextDocument.content_sha256.label('document_hash'), AiContextDocument.title,
        AiContextDocument.updated_at.label('document_updated'), AiContextDocument.expires_at,
        AiContextChunk.id.label('chunk_id'), AiContextChunk.chunk_index,
        AiContextChunk.content_sha256.label('chunk_hash')).select_from(AiContextSource).join(AiContextDocument,
            AiContextDocument.source_id == AiContextSource.id).join(AiContextChunk,
            AiContextChunk.document_id == AiContextDocument.id).where(
        AiContextSource.tenant_id == tenant_id, AiContextSource.is_active.is_(True),
        AiContextDocument.is_active.is_(True),
        or_(AiContextDocument.expires_at.is_(None), AiContextDocument.expires_at > utc_now()))
    if source_types is not None:
        metadata = metadata.where(AiContextSource.source_type.in_(source_types))
    if external_source_ids is not None:
        metadata = metadata.where(AiContextSource.external_source_id.in_(external_source_ids))
    if excluded_source_type:
        metadata = metadata.where(AiContextSource.source_type != excluded_source_type)
    if document_level:
        # Return one row per document, while a chunk edit still changes the aggregate hash.
        # A 50 x 100-page library no longer loses its cache at 4096 individual chunks.
        columns = [column for column in metadata.selected_columns if column.key not in {"chunk_id", "chunk_index", "chunk_hash"}]
        metadata = metadata.with_only_columns(*columns, func.count(AiContextChunk.id).label("chunk_count"),
            func.md5(func.string_agg(AiContextChunk.content_sha256, aggregate_order_by(literal(""),
                AiContextChunk.chunk_index))).label("chunks_hash")).group_by(*columns)
        rows = (await session.execute(metadata.order_by(AiContextSource.id, AiContextDocument.id)
            .limit(MAX_MANIFEST_CHUNKS + 1))).mappings().all()
    else:
        rows = (await session.execute(metadata.order_by(AiContextSource.id, AiContextDocument.id,
            AiContextChunk.chunk_index).limit(MAX_MANIFEST_CHUNKS + 1))).mappings().all()
    if not rows or len(rows) > MAX_MANIFEST_CHUNKS:
        return None
    return as_text(rows)
