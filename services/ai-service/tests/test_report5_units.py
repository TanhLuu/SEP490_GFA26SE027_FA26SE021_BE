"""Unit tests for Report 5: FN-061 AI providers/models, FN-062 usage policy and statistics, FN-063 assistant.

Every database is an in-memory fake session; no PostgreSQL, network or model server is used.
"""
from contextlib import asynccontextmanager
from datetime import datetime, timedelta, timezone
from types import SimpleNamespace
from unittest.mock import AsyncMock, MagicMock, patch
from uuid import UUID, uuid4

import httpx
import pytest
from pydantic import ValidationError

from app.api.dependencies.service_auth import BoundaryError
from app.core.config import Settings
from app.models import AiProvider
from app.providers.openai_compatible import OpenAiCompatibleTransport
from app.features.admin_configuration.schemas import ModelBody, ProviderBody
from app.features.advisory.schemas import AssistantRequest
from app.features.entitlement.usage_policy_schemas import DEFAULT_USAGE_CONFIGURATION, UsageConfiguration, UsagePolicyChange
from app.features.admin_configuration.service import AdminConfiguration, metadata
from app.features.assistant.conversations import ConversationService, awaiting_reply
from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant.service import GroundedAssistantService
from app.providers.model_selector import validate_base_url
from app.features.execution.output_validation import AssistantOutputValidator
from app.features.admin_configuration.provider_connection import ProviderConnectionTester
from app.features.entitlement.usage_meter import UsageMeter, month_window, require_analysis_capacity
from app.features.entitlement.usage_policy import UsagePolicyService, apply_configuration, configuration, validate_models
from tests.report5 import unit_case

NOW = datetime(2026, 10, 31, 3, 0, tzinfo=timezone.utc)


class FakeSession:
    """Answers scalar() calls in order; records added/deleted rows."""
    def __init__(self, *scalars, get=None, execute=None, models=()):
        self.answers, self.get_value, self.execute_value = list(scalars), get, execute
        self.added, self.deleted, self.models = [], [], list(models)

    async def scalar(self, *_):
        return self.answers.pop(0) if self.answers else None

    async def scalars(self, *_):
        return SimpleNamespace(all=lambda: self.models)

    async def get(self, *_):
        return self.get_value

    async def execute(self, *_args, **_kwargs):
        return self.execute_value

    def add(self, row):
        self.added.append(row)

    async def delete(self, row):
        self.deleted.append(row)

    async def flush(self):
        for row in self.added:
            if getattr(row, "id", None) is None:
                row.id = uuid4()


class FakeSessions:
    def __init__(self, session):
        self.session = session

    @asynccontextmanager
    async def _open(self):
        yield self.session

    def __call__(self):
        return self._open()

    def begin(self):
        return self._open()


class FakeLockConnection:
    async def scalar(self, *_args, **_kwargs):
        return True

    async def commit(self):
        pass

    async def close(self):
        pass


def database(session=None):
    return SimpleNamespace(sessions=FakeSessions(session or FakeSession()),
                           conversation_locks=SimpleNamespace(connect=AsyncMock(return_value=FakeLockConnection())))


def provider_row(**overrides):
    values = dict(id=uuid4(), code="ollama", display_name="Ollama", base_url="http://ollama:11434/v1", is_enabled=True,
                  created_at=NOW, updated_at=NOW)
    values.update(overrides)
    return AiProvider(**values)


def model_body(**overrides):
    values = dict(provider_code="ollama", display_name="Qwen 2.5 3B", provider_model_name="qwen2.5:3b", model_kind="CHAT",
                  context_window=8192, max_output_tokens=1024, is_enabled=True)
    values.update(overrides)
    return ModelBody(**values)


def usage(**overrides):
    values = dict(answer_style="STANDARD", question_max_chars=1000, cache_enabled=True, cache_seconds=300, max_failovers=2,
                  matching_requests_per_company_minute=30, model_max_concurrency=1)
    values.update(overrides)
    return values


# FN-061-01 Manage AI provider and connection configuration

@unit_case("FN-061-01", "UTCID01", "N", pre="Super admin; provider 'ollama' not yet saved", input="PUT provider ollama (display 'Ollama', enabled)",
           ret="Provider row added; response holds only allowlisted metadata (no credentials)")
@pytest.mark.asyncio
async def test_fn061_01_utcid01_create_provider():
    session = FakeSession(None)
    result = await AdminConfiguration(database(session), Settings()).put_provider(
        "ollama", ProviderBody(display_name="Ollama", base_url="http://ollama:11434/v1/", is_enabled=True))
    assert len(session.added) == 1
    assert result["base_url"] == "http://ollama:11434/v1"
    assert set(result) == {"id", "code", "display_name", "base_url", "is_enabled", "created_at", "updated_at"}



@unit_case("FN-061-01", "UTCID04", "B", pre="Super admin", input="base_url port 65536",
           ret="Rejected", exception="ExecutionError AI_CONFIGURATION_INVALID")
def test_fn061_01_utcid04_port_out_of_range():
    with pytest.raises(ExecutionError) as error:
        validate_base_url("http://ollama:65536")
    assert error.value.code == ErrorCode.CONFIGURATION_INVALID



@unit_case("FN-061-01", "UTCID03", "A", pre="Provider 'ollama' still has models", input="DELETE provider ollama",
           ret="Provider kept", exception="BoundaryError 409 AI_ADMIN_PROVIDER_HAS_MODELS")
@pytest.mark.asyncio
async def test_fn061_01_utcid03_delete_with_models():
    session = FakeSession(provider_row(), True)
    with pytest.raises(BoundaryError) as error:
        await AdminConfiguration(database(session), Settings()).delete_provider("ollama")
    assert error.value.code == "AI_ADMIN_PROVIDER_HAS_MODELS"
    assert session.deleted == []


# FN-061-02 Manage models and assign AI capabilities
@unit_case("FN-061-02", "UTCID01", "N", pre="Provider ollama exists", input="model qwen2.5:3b, kind CHAT, context 8192, output 1024",
           ret="Model body accepted")
def test_fn061_02_utcid01_valid_model():
    assert model_body().model_kind == "CHAT"




@unit_case("FN-061-02", "UTCID03", "A", pre="Provider code 'missing' does not exist", input="PUT model on provider 'missing'",
           ret="Nothing saved", exception="BoundaryError 404 AI_ADMIN_PROVIDER_NOT_FOUND")
@pytest.mark.asyncio
async def test_fn061_02_utcid03_provider_missing():
    with pytest.raises(BoundaryError) as error:
        await AdminConfiguration(database(FakeSession(None)), Settings()).put_model("qwen", model_body(provider_code="missing"))
    assert (error.value.code, error.value.status) == ("AI_ADMIN_PROVIDER_NOT_FOUND", 404)



@unit_case("FN-061-02", "UTCID04", "A", pre="Model is referenced by an association package", input="DELETE model qwen",
           ret="Model kept", exception="BoundaryError 409 AI_ADMIN_PACKAGE_REFERENCE")
@pytest.mark.asyncio
async def test_fn061_02_utcid04_delete_referenced_model():
    session = FakeSession(provider_row(), SimpleNamespace(id=uuid4()), True)
    with patch("app.features.admin_configuration.service.used_anywhere", AsyncMock(return_value=False)):
        with pytest.raises(BoundaryError) as error:
            await AdminConfiguration(database(session), Settings()).delete_model("ollama", "qwen")
    assert error.value.code == "AI_ADMIN_PACKAGE_REFERENCE"


# FN-061-03 Test AI connection
def provider_data(base_url="http://ollama:11434/v1"):
    return dict(code="ollama", base_url=base_url)


@unit_case("FN-061-03", "UTCID01", "N", pre="Provider reachable; lists model qwen2.5:3b", input="test provider ollama with discovery",
           ret="success=true, code AI_CONNECTION_OK, models ['qwen2.5:3b']")
@pytest.mark.asyncio
async def test_fn061_03_utcid01_provider_ok():
    probe = SimpleNamespace(success=True, code="AI_CONNECTION_OK", model_available=None, models=("qwen2.5:3b",))
    with patch.object(OpenAiCompatibleTransport, "probe", AsyncMock(return_value=probe)):
        result = await ProviderConnectionTester(Settings()).test(provider_data(), discovery=True)
    assert (result["success"], result["code"], result["models"]) == (True, "AI_CONNECTION_OK", ["qwen2.5:3b"])


@unit_case("FN-061-03", "UTCID03", "A", pre="Saved provider URL is invalid", input="test provider with base_url 'ftp://ollama'",
           ret="success=false, code AI_CONNECTION_CONFIGURATION_INVALID (no request sent)")
@pytest.mark.asyncio
async def test_fn061_03_utcid03_invalid_url():
    result = await ProviderConnectionTester(Settings()).test(provider_data("ftp://ollama"))
    assert (result["success"], result["code"]) == (False, "AI_CONNECTION_CONFIGURATION_INVALID")


@unit_case("FN-061-03", "UTCID04", "A", pre="Model qwen2.5:3b configured as CHAT but server declares only embedding", input="test model",
           ret="success=false, code AI_CONNECTION_MODEL_KIND_UNSUPPORTED")
@pytest.mark.asyncio
async def test_fn061_03_utcid04_kind_mismatch():
    probe = SimpleNamespace(success=True, code="AI_CONNECTION_OK", model_available=True, models=())
    model = dict(code="qwen", provider_model_name="qwen2.5:3b", model_kind="CHAT")
    with patch.object(OpenAiCompatibleTransport, "probe", AsyncMock(return_value=probe)), \
            patch.object(ProviderConnectionTester, "model_kinds", AsyncMock(return_value=("EMBEDDING",))):
        result = await ProviderConnectionTester(Settings()).test(provider_data(), model)
    assert (result["success"], result["code"]) == (False, "AI_CONNECTION_MODEL_KIND_UNSUPPORTED")


@unit_case("FN-061-03", "UTCID02", "N", pre="Ollama /api/show returns capabilities ['completion']", input="read model kinds of qwen2.5:3b",
           ret="('CHAT',)")
@pytest.mark.asyncio
async def test_fn061_03_utcid02_model_kinds():
    transport = httpx.MockTransport(lambda request: httpx.Response(200, json={"capabilities": ["completion"]}))
    assert await ProviderConnectionTester(Settings(), transport=transport).model_kinds(provider_data(), "qwen2.5:3b") == ("CHAT",)


@unit_case("FN-061-03", "UTCID07", "B", pre="Server answers /api/show with text/html", input="read model kinds",
           ret="None (capabilities unknown, not treated as supported)")
@pytest.mark.asyncio
async def test_fn061_03_utcid07_unknown_kinds():
    transport = httpx.MockTransport(lambda request: httpx.Response(200, text="<html></html>", headers={"content-type": "text/html"}))
    assert await ProviderConnectionTester(Settings(), transport=transport).model_kinds(provider_data(), "qwen2.5:3b") is None


@unit_case("FN-061-03", "UTCID05", "A", pre="Provider code 'missing' not saved", input="test connection of 'missing'",
           ret="No probe sent", exception="BoundaryError 404 AI_ADMIN_PROVIDER_NOT_FOUND")
@pytest.mark.asyncio
async def test_fn061_03_utcid05_provider_missing():
    with pytest.raises(BoundaryError) as error:
        await AdminConfiguration(database(FakeSession(None)), Settings()).test_connection("missing")
    assert error.value.status == 404


# FN-062-01 View and update AI usage policy

@unit_case("FN-062-01", "UTCID03", "A", pre="Stored policy has model_max_concurrency = 0", input="read effective configuration",
           ret="Policy unusable", exception="ExecutionError AI_POLICY_NOT_CONFIGURED")
def test_fn062_01_utcid03_bad_policy():
    with pytest.raises(ExecutionError) as error:
        configuration(SimpleNamespace(configuration=usage(model_max_concurrency=0)))
    assert error.value.code == ErrorCode.POLICY_NOT_CONFIGURED






@unit_case("FN-062-01", "UTCID01", "N", pre="A current policy exists", input="save changed configuration",
           ret="Existing row updated; no history appended")
@pytest.mark.asyncio
async def test_fn062_01_utcid01_updates_current():
    row = SimpleNamespace(id=1, configuration=usage())
    session = FakeSession(get=row, models=[SimpleNamespace(max_output_tokens=32768, context_window=131072)])
    change = UsagePolicyChange(configuration=usage(answer_style="CONCISE"))
    result = await UsagePolicyService(database(session), Settings()).change(change)
    assert result['configuration']['answer_style'] == row.configuration['answer_style'] == 'CONCISE'
    assert session.added == []


# FN-062-02 View usage statistics and quota


@unit_case("FN-062-02", "UTCID01", "N", pre="Package allows 10 analyses; 3 used, 0 running", input="check analysis capacity",
           ret="Allowed (no exception)")
@pytest.mark.asyncio
async def test_fn062_02_utcid01_capacity_ok():
    entitlement = SimpleNamespace(ai_usage_limits={"analyses_per_month": 10})
    assert await require_analysis_capacity(FakeSession(3, 0), uuid4(), entitlement) is None


@unit_case("FN-062-02", "UTCID03", "A", pre="Package allows 10 analyses; 10 used", input="check analysis capacity",
           ret="Rejected", exception="ExecutionError AI_ANALYSIS_LIMIT_REACHED")
@pytest.mark.asyncio
async def test_fn062_02_utcid03_limit_reached():
    with pytest.raises(ExecutionError) as error:
        await require_analysis_capacity(FakeSession(10, 0), uuid4(), SimpleNamespace(ai_usage_limits={"analyses_per_month": 10}))
    assert error.value.code == ErrorCode.ANALYSIS_LIMIT_REACHED




@unit_case("FN-062-02", "UTCID02", "N", pre="Model M1 used by 2 associations (3 + 2 requests, 1 failure)", input="read platform statistics",
           ret="One row for M1: requests 5, succeeded 4, failed 1")
@pytest.mark.asyncio
async def test_fn062_02_utcid02_statistics():
    model = uuid4()
    def row(requests, succeeded, failed):
        return dict(model_id=model, provider_code="ollama", model_code="qwen", display_name="Qwen", requests=requests, succeeded=succeeded, failed=failed)
    with patch("app.features.entitlement.usage_meter.across_associations", AsyncMock(return_value=[[row(3, 3, 0)], [row(2, 1, 1)]])):
        stats = await UsageMeter(database()).statistics()
    assert [(m["requests"], m["succeeded"], m["failed"]) for m in stats["models"]] == [(5, 4, 1)]


# FN-063-01 Create conversation and ask the assistant
def ask(message="Hội phí năm nay của hiệp hội là bao nhiêu?", **overrides):
    values = dict(tenant_id=uuid4(), correlation_id="corr-1", retrieval_query=message, user_message=message)
    values.update(overrides)
    return AssistantRequest(**values)


def assistant(settings=None, grounded=None):
    grounded = grounded or MagicMock()
    grounded.execution.database = database()
    return GroundedAssistantService(grounded, settings or apply_configuration(Settings(), DEFAULT_USAGE_CONFIGURATION))


@unit_case("FN-063-01", "UTCID03", "N", pre="Business owner of tenant T1", input="question 'Hội phí năm nay của hiệp hội là bao nhiêu?'",
           ret="Assistant request accepted")
def test_fn063_01_utcid03_request():
    assert ask().user_message.endswith("?")


@unit_case("FN-063-01", "UTCID13", "B", pre="Policy limits questions to 50 characters", input="question of 51 characters",
           ret="Not answered", exception="ExecutionError AI_QUESTION_TOO_LONG")
@pytest.mark.asyncio
async def test_fn063_01_utcid13_too_long():
    settings = apply_configuration(Settings(), DEFAULT_USAGE_CONFIGURATION).model_copy(update={"assistant_max_input_chars": 50})
    with pytest.raises(ExecutionError) as error:
        await assistant(settings)._answer(ask("a" * 51))
    assert error.value.code == ErrorCode.QUESTION_TOO_LONG


@unit_case("FN-063-01", "UTCID04", "A", pre="Owner account tool granted but no open conversation", input="ask with owner_tool, conversation_id = null",
           ret="Not answered", exception="ExecutionError AI_ASSISTANT_INVALID_INPUT")
@pytest.mark.asyncio
async def test_fn063_01_utcid04_tool_without_conversation():
    request = ask(owner_tool={"company_id": str(uuid4()), "ticket": "ticket-123"})
    with pytest.raises(ExecutionError) as error:
        await assistant()._answer(request, service_subject="company-membership-service")
    assert error.value.code == ErrorCode.ASSISTANT_INVALID_INPUT



@unit_case("FN-063-01", "UTCID10", "A", pre="No association document matches; no fallback message", input="ask the question",
           ret="Error returned to caller", exception="ExecutionError AI_CONTEXT_NOT_FOUND")
@pytest.mark.asyncio
async def test_fn063_01_utcid10_no_context():
    grounded = MagicMock()
    grounded.execute = AsyncMock(side_effect=ExecutionError(ErrorCode.CONTEXT_NOT_FOUND))
    with pytest.raises(ExecutionError) as error:
        await assistant(grounded=grounded)._answer(ask())
    assert error.value.code == ErrorCode.CONTEXT_NOT_FOUND


@unit_case("FN-063-01", "UTCID11", "A", pre="Model output contains HTML", input="validate answer '<b>Xin chào</b> tôi là trợ lý'",
           ret="Answer rejected", exception="ExecutionError AI_ASSISTANT_INVALID_RESPONSE")
def test_fn063_01_utcid11_html_rejected():
    with pytest.raises(ExecutionError) as error:
        AssistantOutputValidator(max_chars=200, failure_code=ErrorCode.ASSISTANT_INVALID_RESPONSE).validate("<b>Xin chào</b> tôi là trợ lý ảo")
    assert error.value.code == ErrorCode.ASSISTANT_INVALID_RESPONSE



# FN-063-02 View the open conversation and start a new one


@unit_case("FN-063-02", "UTCID03", "A", pre="Business owner of T1", input="actor id 'account 123' (contains a space)",
           ret="Not created", exception="ExecutionError AI_CONVERSATION_INVALID_INPUT")
@pytest.mark.asyncio
async def test_fn063_02_utcid03_bad_actor():
    with pytest.raises(ExecutionError) as error:
        await ConversationService(database(), Settings()).create(uuid4(), "company-membership-service", "account 123")
    assert error.value.code == ErrorCode.CONVERSATION_INVALID_INPUT



def conversation(active=True, expires=None):
    return SimpleNamespace(id=uuid4(), is_active=active, expires_at=expires or NOW + timedelta(days=1), updated_at=NOW)


@unit_case("FN-063-02", "UTCID04", "A", pre="Conversation belongs to another actor", input="open conversation",
           ret="No messages", exception="ExecutionError AI_CONVERSATION_NOT_FOUND")
@pytest.mark.asyncio
async def test_fn063_02_utcid04_not_owned():
    with pytest.raises(ExecutionError) as error:
        await ConversationService(database(), Settings()).owned(FakeSession(None), uuid4(), uuid4(), "company-membership-service", "account-123")
    assert error.value.code == ErrorCode.CONVERSATION_NOT_FOUND



@unit_case("FN-063-02", "UTCID05", "B", pre="Conversation expires exactly now", input="send a message to it",
           ret="Not answered", exception="ExecutionError AI_CONVERSATION_EXPIRED")
@pytest.mark.asyncio
async def test_fn063_02_utcid05_expired_now():
    with patch("app.features.assistant.conversations.utc_now", return_value=NOW):
        with pytest.raises(ExecutionError) as error:
            await ConversationService(database(), Settings()).owned(FakeSession(conversation(expires=NOW)), uuid4(), uuid4(), "s", "a")
    assert error.value.code == ErrorCode.CONVERSATION_EXPIRED


@unit_case("FN-063-02", "UTCID01", "N", pre="Open conversation C1 of actor 'account-123'", input="start new conversation (deactivate C1)",
           ret="C1 is_active = false")
@pytest.mark.asyncio
async def test_fn063_02_utcid01_deactivate():
    current = conversation()
    await ConversationService(database(FakeSession(current)), Settings()).deactivate(current.id, uuid4(), "s", "account-123")
    assert current.is_active is False


@unit_case("FN-063-02", "UTCID02", "N", pre="Latest assistant message ends with a question", input="check whether the next message is a reply",
           ret="true")
def test_fn063_02_utcid02_awaiting_reply():
    history = [SimpleNamespace(role="ASSISTANT", content="Bạn muốn hỏi về hội phí năm nào?")]
    assert awaiting_reply(history) is True


# FN-061-02 (more)



# FN-061-03 (more)
def show(status=200, payload=None, content_type="application/json"):
    return httpx.MockTransport(lambda request: httpx.Response(status, json=payload, headers={"content-type": content_type})
                               if payload is not None else httpx.Response(status, headers={"content-type": content_type}))


@unit_case("FN-061-03", "UTCID06", "A", pre="Ollama /api/show answers 404", input="read model kinds",
           ret="None (unknown)")
@pytest.mark.asyncio
async def test_fn061_03_utcid06_show_not_found():
    assert await ProviderConnectionTester(Settings(), transport=show(404)).model_kinds(provider_data(), "qwen2.5:3b") is None







@unit_case("FN-061-03", "UTCID08", "B", pre="Provider reachable", input="test provider without discovery",
           ret="No 'models' list in the result")
@pytest.mark.asyncio
async def test_fn061_03_utcid08_no_discovery():
    probe = SimpleNamespace(success=True, code="AI_CONNECTION_OK", model_available=None, models=("qwen2.5:3b",))
    with patch.object(OpenAiCompatibleTransport, "probe", AsyncMock(return_value=probe)):
        result = await ProviderConnectionTester(Settings()).test(provider_data())
    assert "models" not in result
