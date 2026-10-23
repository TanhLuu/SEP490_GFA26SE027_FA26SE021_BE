from datetime import timedelta
from types import SimpleNamespace as Row
from uuid import uuid4
import httpx
import pytest
from usage_policy_helpers import PolicySettings as Settings
from app.db.base import utc_now
from app.schemas.advisory import AssistantRequest
from app.schemas.assistant_account import AssistantAccountContext, AssistantAccountGrant
from app.services.grounded_assistant import GroundedAssistantService
from app.services.assistant_account_client import read_account
from app.services.errors import ErrorCode, ExecutionError


def scoped():
    tenant, company = uuid4(), uuid4()
    request = AssistantRequest(tenant_id=tenant, conversation_id=uuid4(), external_actor_id='owner',
        owner_tool=AssistantAccountGrant(company_id=company, ticket='private-grant-do-not-log'),
        correlation_id='private-boundary', user_message='Gói của tôi còn hạn không?', retrieval_query='question')
    context = AssistantAccountContext(tenant_id=tenant, external_actor_id='owner', company_id=company,
        observed_at=utc_now(), membership_status='ACTIVE')
    return request, context


@pytest.mark.parametrize('invalid', ['subject','stateless','missing_actor'])
async def test_owner_tool_is_only_accepted_for_company_owned_conversations(invalid):
    request, _ = scoped()
    request = request.model_copy(update={'conversation_id':None} if invalid=='stateless' else
        {'external_actor_id':None} if invalid=='missing_actor' else {})
    service = GroundedAssistantService(Row(), Settings(_env_file=None))
    with pytest.raises(ExecutionError) as error:
        await service._answer(request, service_subject='other-service' if invalid=='subject' else 'company-membership-service')
    assert error.value.code == ErrorCode.ASSISTANT_INVALID_INPUT


@pytest.mark.parametrize('invalid', ['actor','tenant','company','stale','future'])
async def test_tool_result_cannot_cross_scope_or_become_stale_authoritative_state(monkeypatch,invalid):
    request, context = scoped()
    updates={'actor':{'external_actor_id':'foreign'},'tenant':{'tenant_id':uuid4()},'company':{'company_id':uuid4()},
        'stale':{'observed_at':utc_now()-timedelta(minutes=6)},'future':{'observed_at':utc_now()+timedelta(minutes=2)}}
    context=context.model_copy(update=updates[invalid]);calls=[]
    class Client:
        async def post(self,url,**kwargs):
            calls.append((url,kwargs))
            return httpx.Response(200,content=context.model_dump_json().encode())
    monkeypatch.setattr('app.services.assistant_account_client._shared_client',lambda timeout:Client())
    with pytest.raises(ExecutionError) as error: await read_account(request,Settings(_env_file=None,AI_ENVIRONMENT='Test'))
    assert error.value.code==ErrorCode.ASSISTANT_INVALID_INPUT and len(calls)==1
    assert 'private-grant-do-not-log' not in repr(request)


@pytest.mark.parametrize('status',[401,403,404,500,302])
async def test_unavailable_or_rejected_tool_remains_unknown_without_retry(monkeypatch,status):
    request,_=scoped();calls=[]
    class Client:
        async def post(self,*args,**kwargs): calls.append(1);return httpx.Response(status)
    monkeypatch.setattr('app.services.assistant_account_client._shared_client',lambda timeout:Client())
    assert await read_account(request,Settings(_env_file=None,AI_ENVIRONMENT='Test')) is None
    assert len(calls)==1


async def test_no_tool_or_missing_production_configuration_causes_no_http(monkeypatch):
    request,_=scoped()
    def forbidden(*args): raise AssertionError('No HTTP should be attempted')
    monkeypatch.setattr('app.services.assistant_account_client._shared_client',forbidden)
    assert await read_account(request,Settings(_env_file=None,AI_ENVIRONMENT='Production')) is None
    assert await read_account(request.model_copy(update={'owner_tool':None}),Settings(_env_file=None)) is None
