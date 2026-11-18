"""One current policy, pinned by content for each logical request."""
import hashlib
import json
from sqlalchemy import select, text
from sqlalchemy.exc import SQLAlchemyError
from functools import wraps

from app.core.errors import BoundaryError
from app.models.usage_policy import AiUsagePolicy
from app.features.entitlement.usage_policy_schemas import UsageConfiguration, DEFAULT_USAGE_CONFIGURATION
from app.core.errors import ErrorCode, ExecutionError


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
        # No saved policy yet: built-in defaults instead of disabling the assistant.
        return DEFAULT_USAGE_CONFIGURATION
    try:
        return UsageConfiguration.model_validate(row.configuration)
    except ValidationError:
        raise ExecutionError(ErrorCode.POLICY_NOT_CONFIGURED) from None


def server_limits(settings):
    """Read-only generation budgets owned by the server configuration."""
    return dict(chat_output_tokens=settings.assistant_max_output_tokens,
        summary_output_tokens=settings.assistant_summary_max_output_tokens,
        matching_output_tokens=settings.matching_max_output_tokens,
        engagement_output_tokens=settings.engagement_max_output_tokens,
        planning_output_tokens=settings.planning_output_tokens,
        clarification_output_tokens=settings.clarification_output_tokens,
        context_max_chars=settings.assistant_context_max_chars, history_max_chars=settings.assistant_history_max_chars,
        document_read_max_calls=settings.document_read_max_calls,
        document_read_max_chunks=settings.document_read_max_chunks,
        document_read_output_tokens=settings.document_read_output_tokens,
        document_read_max_citations=settings.document_read_max_citations,
        document_workflow_timeout_seconds=settings.document_workflow_timeout_seconds)


async def validate_models(session, config, settings):
    from app.models import AiModel, AiProvider
    models = (await session.scalars(select(AiModel).join(AiProvider).where(
        AiModel.is_enabled.is_(True), AiProvider.is_enabled.is_(True), AiModel.model_kind != 'EMBEDDING'))).all()
    if not models:
        raise BoundaryError('AI_MODEL_NOT_CONFIGURED', 422)
    output = max(settings.assistant_max_output_tokens, settings.assistant_summary_max_output_tokens,
        settings.matching_max_output_tokens, settings.engagement_max_output_tokens, settings.document_read_output_tokens)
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
            row = await session.get(AiUsagePolicy, 1)
        return dict(configuration=configuration(row).model_dump(), server_limits=server_limits(self.settings),
            limit_rule='MIN_FUNCTION_MODEL', source='ADMIN_POLICY' if row is not None else 'DEFAULT')

    @persistence_boundary
    async def change(self, body):
        async with self.database.sessions.begin() as session:
            await session.execute(text("SELECT pg_advisory_xact_lock(419520261020)"))
            await validate_models(session, body.configuration, self.settings)
            row = await session.get(AiUsagePolicy, 1)
            if row is None:
                row = AiUsagePolicy(id=1, configuration=body.configuration.model_dump())
                session.add(row)
            else:
                row.configuration = body.configuration.model_dump()
            await session.flush()
            return dict(configuration=configuration(row).model_dump(), server_limits=server_limits(self.settings),
                limit_rule='MIN_FUNCTION_MODEL', source='ADMIN_POLICY')


async def effective_settings(database, settings):
    if getattr(settings, 'usage_policy_fingerprint', None) is not None:
        return settings  # Already pinned for this logical request, including embedding calls.
    if database.sessions is None:
        raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
    try:
        async with database.sessions() as session:
            row = await session.get(AiUsagePolicy, 1)
        config = configuration(row)
        return apply_configuration(settings, config)
    except SQLAlchemyError:
        raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None


def apply_configuration(settings, config):
    # Generation budgets stay as configured on the server; the policy applies only its business choices.
    fingerprint = hashlib.sha256(json.dumps(config.model_dump(), sort_keys=True, separators=(',', ':')).encode()).hexdigest()
    return settings.model_copy(update=dict(usage_policy_fingerprint=fingerprint,
            assistant_max_input_chars=config.question_max_chars,
            conversation_message_max_chars=max(config.question_max_chars, settings.assistant_max_output_chars),
            conversation_history_max_chars=settings.assistant_history_max_chars,
            matching_requests_per_company_minute=config.matching_requests_per_company_minute,
            model_max_concurrency=config.model_max_concurrency,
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
