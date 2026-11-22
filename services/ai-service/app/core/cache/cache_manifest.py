"""What a cached AI answer depends on: the tenant's usable context and the package's model policy.

A cached answer is reused only while every input it was built from is unchanged, so any document, chunk, source,
model or package-policy change produces a different fingerprint. Only identities, versions and hashes are read.
"""
from sqlalchemy import and_, or_, select, func, literal
from sqlalchemy.dialects.postgresql import aggregate_order_by

from app.db.base import utc_now
from app.models import AiContextChunk, AiContextDocument, AiContextSource, AiModel, AiProvider
from app.core.errors import ErrorCode, ExecutionError

MAX_MANIFEST_CHUNKS = 4096


def as_text(rows):
    return [{key: str(value) if value is not None else None for key, value in row.items()} for row in rows]


async def model_manifest(session, entitlement, *, required_kind='CHAT'):
    """Chat models the package may use, with everything that changes their behaviour; None when unpinned."""
    # Legacy/unconfigured model selection has no stable package model policy to cache against.
    if not entitlement.ai_models:
        return None
    candidates = [and_(AiProvider.code == entry['provider_code'], AiModel.code == entry['model_code'])
                  for entry in entitlement.ai_models]
    models = (await session.execute(select(AiProvider.code.label('provider'), AiModel.code.label('model'),
        AiProvider.updated_at.label('provider_updated'), AiModel.updated_at.label('model_updated'),
        AiProvider.is_enabled.label('provider_enabled'), AiModel.is_enabled.label('model_enabled'),
        AiProvider.base_url,
        AiModel.model_kind, AiModel.provider_model_name, AiModel.context_window, AiModel.max_output_tokens)
        .join(AiProvider, AiModel.provider_id == AiProvider.id).where(or_(*candidates))
        .order_by(AiProvider.code, AiModel.code))).mappings().all()
    if not any(row['provider_enabled'] and row['model_enabled'] and row['model_kind'] == required_kind for row in models):
        raise ExecutionError(ErrorCode.MODEL_NOT_CONFIGURED)
    from app.features.execution.feature_scope import current_feature
    return dict(feature=current_feature(), models=as_text(models), policy=dict(subscription=str(entitlement.source_subscription_id),
        plan=str(entitlement.source_plan_version_id), models=entitlement.ai_models, limits=entitlement.ai_usage_limits))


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
