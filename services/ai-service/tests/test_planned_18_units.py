"""18 planned unit test cases for AI Service according to Report5_Testcases_Theo_173_Function.xlsx."""
import pytest
from unittest.mock import AsyncMock, patch, MagicMock
from uuid import UUID, uuid4
from datetime import datetime, timezone
import jwt
from cryptography.hazmat.primitives.asymmetric import rsa

from app.core.config import Settings
from app.services.errors import ErrorCode, ExecutionError
from app.auth.service_jwt import ServiceJwtVerifier, AuthError
from app.schemas.assistant_account import AssistantAccountGrant, AssistantAccountContext
from app.schemas.usage_policy import UsageConfiguration
from app.services.usage_policy import configuration, validate_models
from app.api.dependencies.service_auth import BoundaryError
from app.services.matching_validation import prepare_match, normalize_match_text
from app.schemas.matching import MatchRequest
from app.services.output_validation import AssistantOutputValidator, RecommendationExplanationOutputValidator
from app.services.assistant_account_client import read_account


@pytest.mark.asyncio
async def test_fn_065_01_tc01_read_account_matching_and_fresh():
    """FN-065-01-TC01: Ngữ cảnh tài khoản khớp tenant, actor, company và còn mới."""
    t1 = uuid4()
    c1 = uuid4()
    a1 = "actor_123"
    now = datetime.now(timezone.utc)

    request = MagicMock()
    request.tenant_id = t1
    request.external_actor_id = a1
    request.owner_tool = MagicMock()
    request.owner_tool.company_id = c1
    request.owner_tool.ticket.get_secret_value.return_value = "secret_ticket"

    settings = Settings()

    fake_payload = {
        "tenant_id": str(t1),
        "external_actor_id": a1,
        "company_id": str(c1),
        "observed_at": now.isoformat(),
        "membership_status": "ACTIVE"
    }
    mock_resp = MagicMock()
    mock_resp.status_code = 200
    mock_resp.content = AssistantAccountContext.model_validate(fake_payload).model_dump_json().encode("utf-8")

    mock_client = AsyncMock()
    mock_client.post.return_value = mock_resp

    with patch("app.services.assistant_account_client._shared_client", return_value=mock_client):
        context = await read_account(request, settings)
        assert context is not None
        assert context.tenant_id == t1
        assert context.company_id == c1


@pytest.mark.asyncio
async def test_fn_065_01_tc02_read_account_different_company_raises_execution_error():
    """FN-065-01-TC02: Dữ liệu tài khoản từ company khác."""
    t1 = uuid4()
    c1 = uuid4()
    c2 = uuid4()
    a1 = "actor_123"
    now = datetime.now(timezone.utc)

    request = MagicMock()
    request.tenant_id = t1
    request.external_actor_id = a1
    request.owner_tool = MagicMock()
    request.owner_tool.company_id = c1
    request.owner_tool.ticket.get_secret_value.return_value = "secret_ticket"

    settings = Settings()

    fake_payload = {
        "tenant_id": str(t1),
        "external_actor_id": a1,
        "company_id": str(c2),  # Khác C1
        "observed_at": now.isoformat(),
        "membership_status": "ACTIVE"
    }
    mock_resp = MagicMock()
    mock_resp.status_code = 200
    mock_resp.content = AssistantAccountContext.model_validate(fake_payload).model_dump_json().encode("utf-8")

    mock_client = AsyncMock()
    mock_client.post.return_value = mock_resp

    with patch("app.services.assistant_account_client._shared_client", return_value=mock_client):
        with pytest.raises(ExecutionError) as exc_info:
            await read_account(request, settings)
        assert exc_info.value.code == ErrorCode.ASSISTANT_INVALID_INPUT


def test_fn_065_01_tc03_service_jwt_tampered_token_raises_auth_error():
    """FN-065-01-TC03: Token dịch vụ bị sửa claim nhưng chưa ký lại."""
    private_key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
    public_key = private_key.public_key()

    verifier = ServiceJwtVerifier(
        issuer="https://auth.bizconnect.test",
        audience="ai-service",
        subjects=frozenset({"gateway-service"}),
        keys={"test-kid": public_key}
    )

    now = int(datetime.now(timezone.utc).timestamp())
    payload = {
        "iss": "https://auth.bizconnect.test",
        "aud": "ai-service",
        "sub": "gateway-service",
        "service": "gateway-service",
        "iat": now,
        "nbf": now,
        "exp": now + 120,
        "jti": str(uuid4())
    }
    token = jwt.encode(payload, private_key, algorithm="RS256", headers={"kid": "test-kid", "typ": "JWT"})

    header_b64, payload_b64, sig_b64 = token.split(".")
    tampered_payload_b64 = jwt.utils.base64url_encode(b'{"iss":"https://auth.bizconnect.test","aud":"ai-service","sub":"other","service":"other","iat":' + str(now).encode() + b',"nbf":' + str(now).encode() + b',"exp":' + str(now+120).encode() + b',"jti":"' + str(uuid4()).encode() + b'"}').decode("utf-8")
    tampered_token = f"{header_b64}.{tampered_payload_b64}.{sig_b64}"

    with pytest.raises(AuthError) as exc_info:
        verifier.verify(tampered_token)
    assert exc_info.value.status == 401


def test_fn_065_01_tc04_assistant_account_grant_empty_company_id_raises_value_error():
    """FN-065-01-TC04: Company ID của owner grant rỗng."""
    with pytest.raises(ValueError, match="Company must be scoped"):
        AssistantAccountGrant(company_id=UUID(int=0), ticket="valid_ticket")


def test_fn_038_01_tc01_prepare_match_normalizes_query_and_defaults_top_k():
    """FN-038-01-TC01: Chuẩn hóa query và top_k mặc định."""
    settings = Settings().model_copy(update={"match_default_top_k": 5, "match_max_top_k": 10})
    req = MatchRequest(
        tenant_id=uuid4(),
        owner_company_id=uuid4(),
        subject_type="NEED",
        external_subject_id="need_1",
        subject_version="1",
        query_text="  tìm đối tác hợp tác kinh doanh  ",
        top_k=None
    )
    res = prepare_match(req, settings)
    assert res.query_text == "tìm đối tác hợp tác kinh doanh"
    assert res.top_k == 5


def test_fn_038_01_tc02_prepare_match_top_k_exceeding_max_raises_error():
    """FN-038-01-TC02: top_k vượt match_max_top_k."""
    settings = Settings().model_copy(update={"match_max_top_k": 10})
    req = MatchRequest(
        tenant_id=uuid4(),
        owner_company_id=uuid4(),
        subject_type="NEED",
        external_subject_id="need_1",
        subject_version="1",
        query_text="tìm đối tác",
        top_k=11
    )
    with pytest.raises(ExecutionError) as exc_info:
        prepare_match(req, settings)
    assert exc_info.value.code == ErrorCode.MATCH_INVALID_INPUT


def test_fn_038_01_tc03_normalize_match_text_exceeding_limit_raises_error():
    """FN-038-01-TC03: Query/profile dài hơn giới hạn riêng."""
    settings = Settings().model_copy(update={"match_max_query_chars": 20})
    with pytest.raises(ExecutionError) as exc_info:
        normalize_match_text("A" * 25, settings, profile=False)
    assert exc_info.value.code == ErrorCode.MATCH_INVALID_INPUT


def test_fn_038_01_tc04_normalize_match_text_rejects_credentials():
    """FN-038-01-TC04: Query/profile chứa mẫu bí mật bị cấm."""
    settings = Settings()
    with pytest.raises(ExecutionError) as exc_info:
        normalize_match_text("password: synthetic_unit_test_password", settings, profile=False)
    assert exc_info.value.code == ErrorCode.MATCH_INVALID_INPUT


def test_fn_064_01_tc01_configuration_zero_concurrency_raises_error():
    """FN-064-01-TC01: Cấu hình model_max_concurrency=0 bị từ chối."""
    valid_cfg = {
        "answer_style": "STANDARD",
        "chat_output_tokens": 500,
        "summary_output_tokens": 500,
        "matching_output_tokens": 400,
        "engagement_output_tokens": 300,
        "dialogue_output_tokens": 200,
        "planning_output_tokens": 200,
        "clarification_output_tokens": 200,
        "question_max_chars": 1000,
        "context_max_chars": 5000,
        "history_max_chars": 2000,
        "cache_enabled": True,
        "cache_seconds": 300,
        "max_failovers": 2,
        "matching_requests_per_company_minute": 30,
        "model_max_concurrency": 0
    }
    row = MagicMock()
    row.configuration = valid_cfg
    with pytest.raises(ExecutionError) as exc_info:
        configuration(row)
    assert exc_info.value.code == ErrorCode.POLICY_NOT_CONFIGURED


def test_fn_064_01_tc02_usage_configuration_summary_less_than_chat_raises_error():
    """FN-064-01-TC02: summary_output_tokens nhỏ hơn chat_output_tokens."""
    cfg = {
        "answer_style": "STANDARD",
        "chat_output_tokens": 600,
        "summary_output_tokens": 400,
        "matching_output_tokens": 400,
        "engagement_output_tokens": 300,
        "dialogue_output_tokens": 200,
        "planning_output_tokens": 200,
        "clarification_output_tokens": 200,
        "question_max_chars": 1000,
        "context_max_chars": 5000,
        "history_max_chars": 2000,
        "cache_enabled": True,
        "cache_seconds": 300,
        "max_failovers": 2,
        "matching_requests_per_company_minute": 30,
        "model_max_concurrency": 5
    }
    with pytest.raises(ValueError, match="Giới hạn tóm tắt phải từ giới hạn trả lời chat trở lên"):
        UsageConfiguration.model_validate(cfg)


def test_fn_064_01_tc03_usage_configuration_step_exceeds_chat_raises_error():
    """FN-064-01-TC03: Token cho bước dialogue/planning/clarification vượt token chat."""
    cfg = {
        "answer_style": "STANDARD",
        "chat_output_tokens": 500,
        "summary_output_tokens": 600,
        "matching_output_tokens": 400,
        "engagement_output_tokens": 300,
        "dialogue_output_tokens": 550,
        "planning_output_tokens": 200,
        "clarification_output_tokens": 200,
        "question_max_chars": 1000,
        "context_max_chars": 5000,
        "history_max_chars": 2000,
        "cache_enabled": True,
        "cache_seconds": 300,
        "max_failovers": 2,
        "matching_requests_per_company_minute": 30,
        "model_max_concurrency": 5
    }
    with pytest.raises(ValueError, match="Các bước xử lý hội thoại không được vượt giới hạn trả lời chat"):
        UsageConfiguration.model_validate(cfg)


def test_fn_064_01_tc04_configuration_string_instead_of_bool_raises_error():
    """FN-064-01-TC04: Cấu hình lưu dùng chuỗi thay cho bool strict."""
    cfg = {
        "answer_style": "STANDARD",
        "chat_output_tokens": 500,
        "summary_output_tokens": 500,
        "matching_output_tokens": 400,
        "engagement_output_tokens": 300,
        "dialogue_output_tokens": 200,
        "planning_output_tokens": 200,
        "clarification_output_tokens": 200,
        "question_max_chars": 1000,
        "context_max_chars": 5000,
        "history_max_chars": 2000,
        "cache_enabled": "true",
        "cache_seconds": 300,
        "max_failovers": 2,
        "matching_requests_per_company_minute": 30,
        "model_max_concurrency": 5
    }
    row = MagicMock()
    row.configuration = cfg
    with pytest.raises(ExecutionError) as exc_info:
        configuration(row)
    assert exc_info.value.code == ErrorCode.POLICY_NOT_CONFIGURED


def test_fn_065_01_tc05_assistant_output_validator_rejects_html():
    """FN-065-01-TC05: Output HTML bị từ chối theo hợp đồng plain text."""
    validator = AssistantOutputValidator(max_chars=200, failure_code=ErrorCode.ASSISTANT_INVALID_RESPONSE)
    with pytest.raises(ExecutionError) as exc_info:
        validator.validate("<b>Xin chào</b> tôi là trợ lý ảo")
    assert exc_info.value.code == ErrorCode.ASSISTANT_INVALID_RESPONSE


def test_fn_038_02_tc01_explanation_validator_rejects_empty():
    """FN-038-02-TC01: Diễn giải trống hoặc vượt max_chars."""
    validator = RecommendationExplanationOutputValidator(max_chars=200)
    with pytest.raises(ExecutionError) as exc_info:
        validator.validate("   ")
    assert exc_info.value.code == ErrorCode.EXPLANATION_INVALID_RESPONSE


def test_fn_038_02_tc02_explanation_validator_valid_vietnamese():
    """FN-038-02-TC02: Diễn giải văn xuôi tiếng Việt hợp lệ."""
    validator = RecommendationExplanationOutputValidator(max_chars=200)
    text = "Hai doanh nghiệp có nhu cầu và sản phẩm phù hợp để kết nối hợp tác."
    res = validator.validate(text)
    assert res == text


def test_fn_038_02_tc03_explanation_validator_rejects_non_vietnamese():
    """FN-038-02-TC03: Lời giải thích không đáp ứng yêu cầu ngôn ngữ."""
    validator = RecommendationExplanationOutputValidator(max_chars=200)
    with pytest.raises(ExecutionError) as exc_info:
        validator.validate("This match is suitable for both companies.")
    assert exc_info.value.code == ErrorCode.EXPLANATION_INVALID_RESPONSE


@pytest.mark.asyncio
async def test_fn_064_01_tc05_validate_models_output_exceeds_model_raises_error():
    """FN-064-01-TC05: Hạn mức output vượt khả năng model đã cấu hình."""
    model = MagicMock()
    model.max_output_tokens = 100
    model.context_window = 4096

    session = AsyncMock()
    scalars_mock = MagicMock()
    scalars_mock.all.return_value = [model]
    session.scalars.return_value = scalars_mock

    cfg = UsageConfiguration.model_validate({
        "answer_style": "STANDARD",
        "chat_output_tokens": 200,
        "summary_output_tokens": 200,
        "matching_output_tokens": 100,
        "engagement_output_tokens": 100,
        "dialogue_output_tokens": 100,
        "planning_output_tokens": 100,
        "clarification_output_tokens": 100,
        "question_max_chars": 500,
        "context_max_chars": 1000,
        "history_max_chars": 500,
        "cache_enabled": True,
        "cache_seconds": 300,
        "max_failovers": 2,
        "matching_requests_per_company_minute": 30,
        "model_max_concurrency": 5
    })

    with pytest.raises(BoundaryError) as exc_info:
        await validate_models(session, cfg)
    assert exc_info.value.status == 422
    assert exc_info.value.code == "AI_USAGE_POLICY_OUTPUT_EXCEEDS_MODEL"


def test_fn_064_01_tc06_configuration_valid_returns_usage_configuration():
    """FN-064-01-TC06: Cấu hình usage lưu hợp lệ."""
    valid_cfg = {
        "answer_style": "STANDARD",
        "chat_output_tokens": 500,
        "summary_output_tokens": 500,
        "matching_output_tokens": 400,
        "engagement_output_tokens": 300,
        "dialogue_output_tokens": 200,
        "planning_output_tokens": 200,
        "clarification_output_tokens": 200,
        "question_max_chars": 1000,
        "context_max_chars": 5000,
        "history_max_chars": 2000,
        "cache_enabled": True,
        "cache_seconds": 300,
        "max_failovers": 2,
        "matching_requests_per_company_minute": 30,
        "model_max_concurrency": 1
    }
    row = MagicMock()
    row.configuration = valid_cfg
    res = configuration(row)
    assert isinstance(res, UsageConfiguration)
    assert res.model_max_concurrency == 1
