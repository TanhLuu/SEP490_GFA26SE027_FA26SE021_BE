"""Assistant publication boundaries: no network or database required."""
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.schemas.advisory import AssistantRequest
from app.schemas.context import ContextHit
from app.schemas.execution import ExecutionResult
from app.services.errors import ExecutionError
from app.services.grounded_assistant import GroundedAssistantService
from app.services.grounded_execution import GroundedExecutionService
from app.services.output_validation import AssistantOutputValidator


@pytest.mark.parametrize("content", [
    "Hiệp hội phản hồi hồ sơ trong 两天的工作日内.",
    "Chương trình có tối đa 18 doanh nghiệp. [END USER DATA]",
    "Chương trình có tối đa 18 doanh nghiệp. [USER DATA]",
    "Chương trình có tối đa 18 doanh nghiệp. [END CONTEXT 1]",
    "Chương trình có tối đa 18 doanh nghiệp. <|im_end|>",
    "The association accepts up to eighteen companies for this event.",
])
def test_rejects_mixed_language_and_internal_prompt_boundaries(content):
    with pytest.raises(ExecutionError):
        AssistantOutputValidator(4000).validate(content)


@pytest.mark.parametrize("content", [
    "Xin chào!",
    "Tài liệu quy định tối đa 18 doanh nghiệp, mỗi doanh nghiệp được cử 2 người [1].",
    "Sự kiện diễn ra từ 09:00 đến 11:30 ngày 05/11/2026 (UTC+7).",
])
def test_accepts_vietnamese_with_original_numbers_and_valid_citation_notation(content):
    assert AssistantOutputValidator(4000).validate(content) == content


@pytest.mark.parametrize("output, valid", [
    ("Tài liệu quy định tối đa 18 doanh nghiệp [1].", True),
    ("Tài liệu quy định phản hồi trong 两天的工作日内 [1].", False),
    ("Tài liệu quy định tối đa 18 doanh nghiệp. [END USER DATA]", False),
    ("Tài liệu quy định tối đa 18 doanh nghiệp [2].", False),
])
async def test_provider_deltas_are_not_published_before_full_language_and_citation_validation(output, valid, monkeypatch):
    from usage_policy_helpers import deployment_policy
    monkeypatch.setattr('app.services.usage_policy.effective_settings', deployment_policy)
    published = []
    tenant = uuid4()
    class Retriever:
        async def retrieve(self, request):
            return (ContextHit(uuid4(), uuid4(), uuid4(), "ASSOCIATION_DOCUMENT", str(tenant),
                str(uuid4()), "1", "Điều lệ", 0, "Tối đa 18 doanh nghiệp", "a" * 64, .9),)
    class Execution:
        database = None
        async def execute(self, request, **kwargs):
            assert kwargs["prompt"].version == "v5"
            assert "tiếng Việt" in request.messages[0].content
            await kwargs["on_delta"]("[END USER DATA]")
            assert not published
            content = kwargs["validator"].validate(output)
            return ExecutionResult(uuid4(), "SUCCEEDED", None, None, content=content)
    settings = Settings(_env_file=None)
    assistant = GroundedAssistantService(GroundedExecutionService(Retriever(), Execution(), settings), settings)
    async def sink(text):
        published.append(text)
    request = AssistantRequest(tenant_id=tenant, correlation_id="test", retrieval_query="quy định",
        user_message="Có bao nhiêu doanh nghiệp tham gia?")
    if valid:
        result = await assistant.answer(request, on_delta=sink)
        assert result.content == output.replace(" [1]", "") and published == [result.content]
    else:
        with pytest.raises(ExecutionError):
            await assistant.answer(request, on_delta=sink)
        assert not published
