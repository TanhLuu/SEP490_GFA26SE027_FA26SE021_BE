from typing import Literal
from uuid import UUID
from pydantic import BaseModel, ConfigDict, Field, model_validator


class UsageConfiguration(BaseModel):
    model_config = ConfigDict(extra='forbid', strict=True)
    answer_style: Literal['CONCISE', 'STANDARD', 'DETAILED'] = 'STANDARD'
    chat_output_tokens: int = Field(default=768, ge=128, le=4096)
    summary_output_tokens: int = Field(default=1280, ge=128, le=4096)
    matching_output_tokens: int = Field(default=512, ge=128, le=2048)
    engagement_output_tokens: int = Field(default=768, ge=128, le=4096)
    context_max_chars: int = Field(default=6000, ge=1024, le=12000)
    history_max_chars: int = Field(default=3000, ge=0, le=8000)
    cache_enabled: bool = True
    cache_seconds: int = Field(default=604800, ge=30, le=2592000)
    max_failovers: int = Field(default=1, ge=0, le=2)

    @model_validator(mode='after')
    def coherent(self):
        if self.summary_output_tokens < self.chat_output_tokens:
            raise ValueError('Summary limit must cover chat limit')
        return self


class UsagePolicyChange(BaseModel):
    model_config = ConfigDict(extra='forbid')
    request_id: UUID
    actor_account_id: UUID
    expected_version: int = Field(ge=0, strict=True)
    configuration: UsageConfiguration | None = None
    restore_version: int | None = Field(default=None, ge=1, strict=True)

    @model_validator(mode='after')
    def valid_change(self):
        if self.request_id.int == 0 or self.actor_account_id.int == 0:
            raise ValueError('Empty identity')
        if (self.configuration is None) == (self.restore_version is None):
            raise ValueError('Choose configuration or restore version')
        return self
