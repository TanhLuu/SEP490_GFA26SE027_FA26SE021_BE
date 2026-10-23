"""One DB policy revision per logical request; model capabilities remain upper bounds."""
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



def configuration(row):
    from pydantic import ValidationError
    if row is None:
        raise ExecutionError(ErrorCode.POLICY_NOT_CONFIGURED)
    try:
        return UsageConfiguration.model_validate(row.configuration)
    except ValidationError:
        raise ExecutionError(ErrorCode.POLICY_NOT_CONFIGURED) from None


def view(row, settings=None):
    config = configuration(row)
    return dict(version=row.version, configuration=config.model_dump(),
        actor_account_id=row.actor_account_id, created_at=row.created_at)


async def validate_models(session, config):
    from app.models import AiModel, AiProvider
    models = (await session.scalars(select(AiModel).join(AiProvider).where(
        AiModel.is_enabled.is_(True), AiProvider.is_enabled.is_(True), AiModel.model_kind != 'EMBEDDING'))).all()
    if not models:
        raise BoundaryError('AI_MODEL_NOT_CONFIGURED', 422)
    output = max(config.chat_output_tokens, config.summary_output_tokens,
        config.matching_output_tokens, config.engagement_output_tokens)
    for model in models:
        if model.max_output_tokens is None or output > model.max_output_tokens:
            raise BoundaryError('AI_USAGE_POLICY_OUTPUT_EXCEEDS_MODEL', 422)
        if model.context_window is None or output + config.question_max_chars > model.context_window:
            raise BoundaryError('AI_USAGE_POLICY_INPUT_EXCEEDS_MODEL', 422)
    # The prompt assembler trims history/documents to each selected model's window.



class UsagePolicyService:
    def __init__(self, database, settings):
        self.database, self.settings = database, settings
        if database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)

    @persistence_boundary
    async def get(self):
        async with self.database.sessions() as session:
            row = await session.scalar(select(AiUsagePolicyRevision).order_by(
                AiUsagePolicyRevision.version.desc()).limit(1))
        return dict(current=view(row, self.settings),
            limit_rule='MIN_FUNCTION_MODEL', source='ADMIN_POLICY')

    @persistence_boundary
    async def change(self, body):
        async with self.database.sessions.begin() as session:
            await session.execute(text("SELECT pg_advisory_xact_lock(419520261020)"))
            old = await session.get(AiUsagePolicyRevision, body.request_id)
            current = await session.scalar(select(AiUsagePolicyRevision).order_by(AiUsagePolicyRevision.version.desc()).limit(1))
            if old:
                if old.actor_account_id != body.actor_account_id or old.version != body.expected_version + 1 or (
                        old.configuration != body.configuration.model_dump()):
                    raise BoundaryError('AI_USAGE_POLICY_CONFLICT', 409)
                return dict(current=view(current, self.settings), duplicate=True)
            if (current.version if current else 0) != body.expected_version:
                raise BoundaryError('AI_USAGE_POLICY_CONFLICT', 409)
            await validate_models(session, body.configuration)
            row = AiUsagePolicyRevision(id=body.request_id, version=body.expected_version + 1,
                actor_account_id=body.actor_account_id,
                configuration=body.configuration.model_dump(), created_at=utc_now())
            session.add(row)
            await session.flush()
            return dict(current=view(row, self.settings), duplicate=False)


async def effective_settings(database, settings):
    if getattr(settings, 'usage_policy_version', None) is not None:
        return settings  # Already pinned for this logical request, including embedding calls.
    if database.sessions is None:
        raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
    try:
        async with database.sessions() as session:
            row = await session.scalar(select(AiUsagePolicyRevision).order_by(AiUsagePolicyRevision.version.desc()).limit(1))
        config = configuration(row)
        return apply_configuration(settings, config, row.version)
    except SQLAlchemyError:
        raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None


def apply_configuration(settings, config, version):
    return settings.model_copy(update=dict(usage_policy_version=version,
            assistant_max_input_chars=config.question_max_chars,
            conversation_message_max_chars=max(config.question_max_chars, settings.assistant_max_output_chars),
            conversation_history_max_chars=config.history_max_chars,
            dialogue_output_tokens=config.dialogue_output_tokens,
            planning_output_tokens=config.planning_output_tokens,
            clarification_output_tokens=config.clarification_output_tokens,
            matching_requests_per_company_minute=config.matching_requests_per_company_minute,
            model_max_concurrency=config.model_max_concurrency,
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
        cap = settings.matching_max_output_tokens
    elif 'engagement' in capability:
        cap = settings.engagement_max_output_tokens
    elif capability in {'assistant.grounded', 'assistant.understanding', 'assistant.intent'}:
        cap = settings.assistant_summary_max_output_tokens
    else:
        cap = settings.assistant_max_output_tokens
    return min(requested, cap) if requested is not None else cap
