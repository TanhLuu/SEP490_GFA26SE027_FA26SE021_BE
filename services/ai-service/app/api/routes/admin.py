from app.application.features.admin.commands import DeleteModelCommand, DeleteProviderCommand, PutModelCommand, PutProviderCommand, TestConnectionCommand
from app.application.features.admin.queries import AvailableModelsQuery, GetStatisticsQuery, GetTenantModelPolicyQuery, GetTokenUsageQuery, ListAdaptersQuery, ListModelsQuery, ListProvidersQuery
from app.application.features.admin.handlers import (
    AvailableModelsQueryHandler, GetTokenUsageQueryHandler, ListAdaptersQueryHandler,
    ListModelsQueryHandler, ListProvidersQueryHandler, PutModelCommandHandler, PutProviderCommandHandler,
    GetStatisticsQueryHandler, TestConnectionCommandHandler, GetTenantModelPolicyQueryHandler,
    DeleteModelCommandHandler, DeleteProviderCommandHandler,
)
from typing import Annotated
from uuid import UUID

from fastapi import APIRouter, Depends, Path, Query, Request
from fastapi.encoders import jsonable_encoder
from fastapi.responses import JSONResponse

from app.api.dependencies.service_auth import ServiceCall, require_admin_subject, require_service_call
from app.schemas.admin import ModelBody, ProviderBody, ModelConnectionBody
from app.schemas.admin import TokenResetBody
from app.application.features.admin.commands import ResetTokensCommand
from app.application.features.admin.handlers import ResetTokensCommandHandler
from app.schemas.usage_policy import UsagePolicyChange
from app.services.usage_policy import UsagePolicyService
from pydantic import BaseModel, ConfigDict, field_validator
from app.services.cache_administration import CacheAdministration


class CacheResetBody(BaseModel):
    model_config = ConfigDict(extra='forbid')
    request_id: UUID
    actor_account_id: UUID
    tenant_id: UUID | None = None

    @field_validator('request_id', 'actor_account_id', 'tenant_id')
    @classmethod
    def nonempty(cls, value):
        if value is not None and value.int == 0:
            raise ValueError('Empty identity')
        return value


async def require_admin_call(request: Request, call: ServiceCall = Depends(require_service_call)):
    require_admin_subject(request, call.subject)
    return call


router = APIRouter(prefix="/internal/ai/admin", tags=["Internal AI administration"], dependencies=[Depends(require_admin_call)])
Call = Annotated[ServiceCall, Depends(require_admin_call)]
CodePath = Annotated[str, Path(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")]
ProviderQuery = Annotated[str, Query(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")]


@router.get('/cache')
async def cache_status(request: Request, call: Call, tenant_id: UUID | None = None):
    return response(call, await CacheAdministration(request.app.state.database).status(tenant_id))


@router.post('/cache/reset')
async def reset_cache(body: CacheResetBody, request: Request, call: Call):
    return response(call, await CacheAdministration(request.app.state.database).reset(body))


@router.get('/usage-policy')
async def usage_policy(request: Request, call: Call):
    return response(call, await UsagePolicyService(request.app.state.database, request.app.state.settings).get())


@router.put('/usage-policy')
async def update_usage_policy(body: UsagePolicyChange, request: Request, call: Call):
    return response(call, await UsagePolicyService(request.app.state.database, request.app.state.settings).change(body))


@router.post('/token-usage/reset')
async def reset_tokens(body: TokenResetBody, request: Request, call: Call):
    return response(call, await ResetTokensCommandHandler(request.app.state.database, request.app.state.settings).handle(ResetTokensCommand(body)))


@router.delete("/providers/{provider_code}")
async def delete_provider(provider_code: CodePath, request: Request, call: Call):
    return response(call, await DeleteProviderCommandHandler(request.app.state.database, request.app.state.settings).handle(DeleteProviderCommand(provider_code)))


@router.delete("/models/{model_code}")
async def delete_model(model_code: CodePath, provider_code: ProviderQuery, request: Request, call: Call):
    return response(call, await DeleteModelCommandHandler(request.app.state.database, request.app.state.settings).handle(DeleteModelCommand(provider_code, model_code)))


def response(call, value):
    return JSONResponse(jsonable_encoder(value), headers={"X-Correlation-Id": call.correlation_id, "Cache-Control": "no-store"})


@router.get("/adapters")
async def adapters(request: Request, call: Call):
    return response(call, await ListAdaptersQueryHandler(request.app.state.database, request.app.state.settings).handle(ListAdaptersQuery()))


@router.get("/providers")
async def providers(request: Request, call: Call):
    return response(call, await ListProvidersQueryHandler(request.app.state.database, request.app.state.settings).handle(ListProvidersQuery()))


@router.put("/providers/{provider_code}")
async def provider(provider_code: CodePath, body: ProviderBody, request: Request, call: Call):
    return response(call, await PutProviderCommandHandler(request.app.state.database, request.app.state.settings).handle(PutProviderCommand(provider_code, body)))


@router.get("/models")
async def models(request: Request, call: Call):
    return response(call, await ListModelsQueryHandler(request.app.state.database, request.app.state.settings).handle(ListModelsQuery()))


@router.post("/providers/{provider_code}/test")
async def test_provider(provider_code: CodePath, request: Request, call: Call):
    return response(call, await TestConnectionCommandHandler(request.app.state.database, request.app.state.settings).handle(TestConnectionCommand(provider_code)))


@router.get("/providers/{provider_code}/available-models")
async def available_models(provider_code: CodePath, request: Request, call: Call):
    return response(call, await AvailableModelsQueryHandler(request.app.state.database, request.app.state.settings).handle(AvailableModelsQuery(provider_code)))


@router.post("/models/{model_code}/test")
async def test_model(model_code: CodePath, body: ModelConnectionBody, request: Request, call: Call):
    return response(call, await TestConnectionCommandHandler(request.app.state.database, request.app.state.settings).handle(TestConnectionCommand(body.provider_code, model_code)))


@router.put("/models/{model_code}")
async def model(model_code: CodePath, body: ModelBody, request: Request, call: Call):
    return response(call, await PutModelCommandHandler(request.app.state.database, request.app.state.settings).handle(PutModelCommand(model_code, body)))


@router.get("/tenants/{tenant_id}/model-policy")
async def tenant_model_policy(tenant_id: UUID, request: Request, call: Call):
    return response(call, await GetTenantModelPolicyQueryHandler(request.app.state.database, request.app.state.settings).handle(GetTenantModelPolicyQuery(tenant_id)))


@router.get("/tenants/{tenant_id}/token-usage")
async def token_usage(tenant_id: UUID, request: Request, call: Call):
    return response(call, await GetTokenUsageQueryHandler(request.app.state.database, request.app.state.settings).handle(GetTokenUsageQuery(tenant_id)))


@router.get("/statistics")
async def statistics(request: Request, call: Call):
    return response(call, await GetStatisticsQueryHandler(request.app.state.database, request.app.state.settings).handle(GetStatisticsQuery()))
