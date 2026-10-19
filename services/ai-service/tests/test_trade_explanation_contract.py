import pytest
from app.services.output_validation import RecommendationExplanationOutputValidator
from app.services.errors import ExecutionError
from app.prompts.registry import PROMPTS
from app.schemas.integration import ExplanationBody

def test_vietnamese_explanation_and_prompt_keep_missing_data_distinct():
    value="Bài bán hộp giấy có sản phẩm liên quan đến nhu cầu mua. Chưa có thời gian giao hàng, hai bên cần xác nhận thêm."
    assert RecommendationExplanationOutputValidator(1000).validate(value)==value
    assert PROMPTS["recommendation.explanation"].version=="v2"

@pytest.mark.parametrize("value",["Relevant supplier with matching products."," ","<script>không an toàn</script>"])
def test_explanation_rejects_wrong_language_empty_or_markup(value):
    with pytest.raises(ExecutionError): RecommendationExplanationOutputValidator(1000).validate(value)

def test_matched_post_evidence_is_optional_and_bounded():
    from pydantic import ValidationError
    from uuid import uuid4
    base=dict(tenant_id=uuid4(),recommendation_run_id=uuid4(),recommendation_result_id=uuid4(),subject_text="Cần mua hộp")
    assert ExplanationBody(**base).matched_post_text is None
    assert ExplanationBody(**base,matched_post_text="Bán hộp giấy").matched_post_text=="Bán hộp giấy"
    with pytest.raises(ValidationError): ExplanationBody(**base,matched_post_text="x"*8001)


@pytest.mark.asyncio
async def test_failed_explanation_can_retry_but_live_attempts_share_a_key():
    from types import SimpleNamespace
    from contextlib import asynccontextmanager
    from uuid import uuid4
    from app.schemas.advisory import ExplanationRequest
    from app.services.recommendation_explanation import explanation_execution_key
    from app.services.advisory_support import scoped_execution_key
    request=ExplanationRequest(tenant_id=uuid4(),recommendation_run_id=uuid4(),recommendation_result_id=uuid4(),subject_text="Mua hộp",correlation_id="retry-test",idempotency_key="snapshot")
    base=scoped_execution_key(str(request.recommendation_result_id),request.idempotency_key)
    latest=None
    class Session:
        async def scalar(self, query): return latest
    @asynccontextmanager
    async def sessions(): yield Session()
    database=SimpleNamespace(sessions=sessions)
    assert await explanation_execution_key(database,request,"input","recommendation.explanation")==base
    latest=SimpleNamespace(id=uuid4(),status="FAILED",request_fingerprint="input",idempotency_key=base)
    retry=await explanation_execution_key(database,request,"input","recommendation.explanation")
    assert retry==await explanation_execution_key(database,request,"input","recommendation.explanation") and retry!=base and len(retry)<=128
    latest=SimpleNamespace(id=uuid4(),status="RUNNING",request_fingerprint="input",idempotency_key=retry)
    assert await explanation_execution_key(database,request,"input","recommendation.explanation")==retry
    with pytest.raises(ExecutionError): await explanation_execution_key(database,request,"different-input","recommendation.explanation")
