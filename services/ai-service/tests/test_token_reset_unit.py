from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4
import httpx
import pytest
from app.db.base import utc_now
from app.main import create_app
from app.schemas.admin import TokenResetBody
from app.services.errors import ExecutionError, ErrorCode
from app.services.token_reset import TokenResetService
from service_tokens import ServiceTokens

PATH = '/internal/ai/admin/token-usage/reset'


def body(**changes):
    return dict(request_id=str(uuid4()), actor_account_id=str(uuid4()), period_kind='DAILY', **changes)


async def test_reset_requires_admin_machine_subject_and_valid_body(tmp_path, monkeypatch):
    keys = ServiceTokens(tmp_path/'public.pem', subject='platform-tenant-service')
    app = create_app(keys.settings(AI_ADMIN_SERVICE_SUBJECTS=keys.subject, AI_PLATFORM_ENTITLEMENT_KEY_ID=keys.kid,
        AI_ALLOWED_SERVICE_SUBJECTS=keys.subject+',company-membership-service'))
    reset = AsyncMock(return_value=dict(affected_tenants=0))
    monkeypatch.setattr(TokenResetService, 'reset', reset)
    headers={'Authorization':'Bearer '+keys.token(), 'X-Correlation-Id':'reset-test'}
    async with app.router.lifespan_context(app):
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app),base_url='http://test') as client:
            assert (await client.post(PATH,json=body())).status_code==401
            spoof={**headers,'Authorization':'Bearer '+keys.token(changes={'sub':'company-membership-service','service':'company-membership-service'}),'X-Role':'SUPER_ADMIN'}
            assert (await client.post(PATH,json=body(),headers=spoof)).status_code==403
            for invalid in ({'period_kind':'YEARLY'}, {'period_kind':True}, {'request_id':str(uuid4()).replace('-', '')[:20]},
                            {'actor_account_id':'00000000-0000-0000-0000-000000000000'}, {'role':'SUPER_ADMIN'}):
                value=body();value.update(invalid)
                assert (await client.post(PATH,json=value,headers=headers)).status_code==422
            assert reset.await_count==0
            assert (await client.post(PATH,json=body(),headers=headers)).status_code==200
            assert reset.await_count==1


async def test_duplicate_reset_is_not_applied_again_and_conflicting_reuse_is_rejected():
    value=TokenResetBody(**body())
    previous=SimpleNamespace(id=value.request_id,actor_account_id=value.actor_account_id,tenant_id=None,period_kind='DAILY',
        affected_tenants=2,cleared_tokens=42,created_at=utc_now())
    session=SimpleNamespace(execute=AsyncMock(),get=AsyncMock(return_value=previous))
    class Transaction:
        async def __aenter__(self):return session
        async def __aexit__(self,*args):pass
    service=TokenResetService(SimpleNamespace(sessions=SimpleNamespace(begin=lambda:Transaction())))
    result=await service.reset(value)
    assert result['duplicate'] and result['cleared_tokens']==42
    with pytest.raises(ExecutionError) as error:
        await service.reset(value.model_copy(update={'period_kind':'MONTHLY'}))
    assert error.value.code==ErrorCode.TOKEN_RESET_CONFLICT


async def test_reset_without_database_fails_closed():
    with pytest.raises(ExecutionError) as error:
        await TokenResetService(SimpleNamespace(sessions=None)).reset(TokenResetBody(**body()))
    assert error.value.code==ErrorCode.PERSISTENCE_UNAVAILABLE
