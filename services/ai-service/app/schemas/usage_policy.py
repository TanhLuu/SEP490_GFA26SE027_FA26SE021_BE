from typing import Literal
from uuid import UUID
from pydantic import BaseModel, ConfigDict, Field, model_validator


class UsageConfiguration(BaseModel):
    model_config = ConfigDict(extra='forbid', strict=True, hide_input_in_errors=True)
    answer_style: Literal['CONCISE', 'STANDARD', 'DETAILED']
    chat_output_tokens: int = Field(gt=0)
    summary_output_tokens: int = Field(gt=0)
    matching_output_tokens: int = Field(gt=0)
    engagement_output_tokens: int = Field(gt=0)
    dialogue_output_tokens: int = Field(gt=0)
    planning_output_tokens: int = Field(gt=0)
    clarification_output_tokens: int = Field(gt=0)
    question_max_chars: int = Field(gt=0)
    context_max_chars: int = Field(ge=0)
    history_max_chars: int = Field(ge=0)
    cache_enabled: bool
    cache_seconds: int = Field(gt=0)
    max_failovers: int = Field(ge=0)
    matching_requests_per_company_minute: int = Field(gt=0)
    model_max_concurrency: int = Field(gt=0)

    @model_validator(mode='after')
    def coherent(self):
        if self.summary_output_tokens < self.chat_output_tokens:
            raise ValueError('Giới hạn tóm tắt phải từ giới hạn trả lời chat trở lên.')
        if max(self.dialogue_output_tokens, self.planning_output_tokens, self.clarification_output_tokens) > self.chat_output_tokens:
            raise ValueError('Các bước xử lý hội thoại không được vượt giới hạn trả lời chat.')
        return self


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
