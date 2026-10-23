"""Explicit DB revision fixture for isolated unit fakes; never a production default."""
from app.schemas.usage_policy import UsageConfiguration
from app.services.usage_policy import apply_configuration

CONFIGURATION = dict(answer_style='STANDARD', chat_output_tokens=768, summary_output_tokens=1280,
    matching_output_tokens=512, engagement_output_tokens=768, dialogue_output_tokens=96,
    planning_output_tokens=256, clarification_output_tokens=128, question_max_chars=8000,
    context_max_chars=6000, history_max_chars=3000, cache_enabled=True, cache_seconds=604800,
    max_failovers=1, matching_requests_per_company_minute=10, model_max_concurrency=2)

def policy(**changes):
    return UsageConfiguration(**(CONFIGURATION | changes))

async def deployment_policy(database, settings):
    return apply_configuration(settings, policy(), 1)


# Unit tests of prompt composition use a fully specified, pinned DB-policy fixture.
# Real Settings stays free of policy values and is tested by test_usage_allowances.
from app.core.config import Settings as RuntimeSettings

class PolicySettings(RuntimeSettings):
    def __init__(self, **values):
        aliases = {
            'AI_ASSISTANT_MAX_INPUT_CHARS':'question_max_chars',
            'AI_ASSISTANT_MAX_OUTPUT_TOKENS':'chat_output_tokens',
            'AI_ASSISTANT_SUMMARY_MAX_OUTPUT_TOKENS':'summary_output_tokens',
            'AI_ENGAGEMENT_MAX_OUTPUT_TOKENS':'engagement_output_tokens',
            'AI_ASSISTANT_CONTEXT_MAX_CHARS':'context_max_chars',
            'AI_ASSISTANT_HISTORY_MAX_CHARS':'history_max_chars',
            'AI_CONVERSATION_HISTORY_MAX_CHARS':'history_max_chars',
            'AI_ASSISTANT_CACHE_SECONDS':'cache_seconds',
        }
        changes = {target: values.pop(alias) for alias,target in aliases.items() if alias in values}
        if changes.get('cache_seconds') == 0:
            changes.update(cache_enabled=False, cache_seconds=CONFIGURATION['cache_seconds'])
        if changes.get('chat_output_tokens', 0) > changes.get('summary_output_tokens', CONFIGURATION['summary_output_tokens']):
            changes['summary_output_tokens'] = changes['chat_output_tokens']
        super().__init__(**values)
        pinned = apply_configuration(self, policy(**changes), 1)
        self.__dict__.update(pinned.__dict__)
