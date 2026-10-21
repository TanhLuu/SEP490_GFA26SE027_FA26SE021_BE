"""An immutable snapshot per call. Package, model and remaining budget always remain upper bounds."""
from sqlalchemy import select, text
from sqlalchemy.exc import SQLAlchemyError
from functools import wraps

from app.api.dependencies.service_auth import BoundaryError
from app.db.base import utc_now
from app.models.usage_policy import AiUsagePolicyRevision
from app.schemas.usage_policy import UsageConfiguration
from app.services.errors import ErrorCode, ExecutionError


def persistence_boundary(operation):
    @wraps(operation)
    async def guarded(*args, **kwargs):
        try:
            return await operation(*args, **kwargs)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
    return guarded


def defaults(settings):
    return UsageConfiguration(chat_output_tokens=max(128, settings.assistant_max_output_tokens),
        summary_output_tokens=max(128, settings.assistant_max_output_tokens, settings.assistant_summary_max_output_tokens),
        engagement_output_tokens=max(128, settings.engagement_max_output_tokens),
        context_max_chars=min(settings.assistant_context_max_chars, 12000),
        history_max_chars=min(settings.assistant_history_max_chars, 8000),
        cache_enabled=settings.assistant_cache_seconds > 0,
        cache_seconds=max(30, min(settings.assistant_cache_seconds, 2592000)))


def view(row, settings):
    return dict(version=row.version if row else 0,
        configuration=row.configuration if row else defaults(settings).model_dump(),
        actor_account_id=row.actor_account_id if row else None,
        created_at=row.created_at if row else None, restored_from=row.restored_from if row else None)


class UsagePolicyService:
    def __init__(self, database, settings):
        self.database, self.settings = database, settings
        if database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)

    @persistence_boundary
    async def get(self):
        async with self.database.sessions() as session:
            rows = (await session.scalars(select(AiUsagePolicyRevision).order_by(
                AiUsagePolicyRevision.version.desc()).limit(20))).all()
        return dict(current=view(rows[0] if rows else None, self.settings),
            history=[view(row, self.settings) for row in rows],
            limit_rule='MIN_SYSTEM_FUNCTION_PACKAGE_MODEL_REMAINING_BUDGET',
            source='ADMIN_POLICY' if rows else 'DEPLOYMENT_DEFAULTS')

    @persistence_boundary
    async def change(self, body):
        async with self.database.sessions.begin() as session:
            await session.execute(text("SELECT pg_advisory_xact_lock(419520261020)"))
            old = await session.get(AiUsagePolicyRevision, body.request_id)
            current = await session.scalar(select(AiUsagePolicyRevision).order_by(AiUsagePolicyRevision.version.desc()).limit(1))
            if old:
                if old.actor_account_id != body.actor_account_id or old.restored_from != body.restore_version or old.version != body.expected_version + 1 or (
                        body.configuration is not None and old.configuration != body.configuration.model_dump()):
                    raise BoundaryError('AI_USAGE_POLICY_CONFLICT', 409)
                return dict(current=view(current, self.settings), duplicate=True)
            if (current.version if current else 0) != body.expected_version:
                raise BoundaryError('AI_USAGE_POLICY_CONFLICT', 409)
            configuration = body.configuration
            if body.restore_version is not None:
                source = await session.scalar(select(AiUsagePolicyRevision).where(AiUsagePolicyRevision.version == body.restore_version))
                if source is None:
                    raise BoundaryError('AI_USAGE_POLICY_NOT_FOUND', 404)
                configuration = UsageConfiguration.model_validate(source.configuration)
            row = AiUsagePolicyRevision(id=body.request_id, version=body.expected_version + 1,
                actor_account_id=body.actor_account_id, restored_from=body.restore_version,
                configuration=configuration.model_dump(), created_at=utc_now())
            session.add(row)
            await session.flush()
            return dict(current=view(row, self.settings), duplicate=False)


async def effective_settings(database, settings):
    if getattr(settings, 'usage_policy_version', None) is not None:
        return settings  # Already pinned for this logical request, including embedding calls.
    try:
        async with database.sessions() as session:
            row = await session.scalar(select(AiUsagePolicyRevision).order_by(AiUsagePolicyRevision.version.desc()).limit(1))
        config = UsageConfiguration.model_validate(row.configuration) if row else defaults(settings)
        return apply_configuration(settings, config, row.version if row else 0)
    except SQLAlchemyError:
        raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None


def apply_configuration(settings, config, version=0):
    return settings.model_copy(update=dict(usage_policy_version=version,
            assistant_max_output_tokens=config.chat_output_tokens,
            assistant_summary_max_output_tokens=config.summary_output_tokens,
            matching_max_output_tokens=config.matching_output_tokens,
            engagement_max_output_tokens=config.engagement_output_tokens,
            assistant_context_max_chars=config.context_max_chars, assistant_history_max_chars=config.history_max_chars,
            assistant_cache_seconds=config.cache_seconds if config.cache_enabled else 0,
            usage_max_failovers=config.max_failovers, assistant_answer_style=config.answer_style))


def function_output_limit(capability, requested, settings):
    if capability == 'embedding.generate':
        return requested
    if 'explanation' in capability:
        cap = getattr(settings, 'matching_max_output_tokens', 512)
    elif 'engagement' in capability:
        cap = settings.engagement_max_output_tokens
    elif capability in {'assistant.grounded', 'assistant.understanding', 'assistant.intent'}:
        cap = settings.assistant_summary_max_output_tokens
    else:
        cap = settings.token_reservation_default_output_tokens
    return min(requested, cap) if requested is not None else cap
