from typing import Literal
from uuid import UUID
from pydantic import BaseModel, ConfigDict, Field, model_validator

# Fields moved to server configuration (app.core.config). Stored revisions and older clients may still send them;
# they are ignored rather than rejected so an existing policy keeps working.
LEGACY_TECHNICAL_KEYS = frozenset({
    'chat_output_tokens', 'summary_output_tokens', 'matching_output_tokens', 'engagement_output_tokens',
    'dialogue_output_tokens', 'planning_output_tokens', 'clarification_output_tokens', 'context_max_chars', 'history_max_chars'})


class UsageConfiguration(BaseModel):
    """Super Admin choices with a business meaning; generation budgets are server-owned."""
    model_config = ConfigDict(extra='forbid', strict=True, hide_input_in_errors=True)
    answer_style: Literal['CONCISE', 'STANDARD', 'DETAILED']
    question_max_chars: int = Field(ge=50, le=8000)
    cache_enabled: bool
    cache_seconds: int = Field(ge=60, le=2592000)
    max_failovers: int = Field(ge=0, le=5)
    matching_requests_per_company_minute: int = Field(ge=1, le=600)
    model_max_concurrency: int = Field(ge=1, le=16)

    @model_validator(mode='before')
    @classmethod
    def drop_legacy_keys(cls, value):
        if isinstance(value, dict):
            return {key: item for key, item in value.items() if key not in LEGACY_TECHNICAL_KEYS}
        return value


# Applied until a Super Admin saves the first revision, so the assistant works on a fresh installation.
DEFAULT_USAGE_CONFIGURATION = UsageConfiguration(answer_style='STANDARD', question_max_chars=2000, cache_enabled=True,
    cache_seconds=604800, max_failovers=1, matching_requests_per_company_minute=10, model_max_concurrency=2)


class UsagePolicyChange(BaseModel):
    model_config = ConfigDict(extra='forbid', hide_input_in_errors=True)
    request_id: UUID
    actor_account_id: UUID
    expected_version: int = Field(ge=0, strict=True)
    configuration: UsageConfiguration

    @model_validator(mode='after')
    def valid_change(self):
        if self.request_id.int == 0 or self.actor_account_id.int == 0:
            raise ValueError('Empty identity')
        return self
