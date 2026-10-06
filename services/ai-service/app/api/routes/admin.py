from app.application.features.admin.commands import ConfigureTenantCommand, PutModelCommand, PutProviderCommand
from app.application.features.admin.queries import GetTenantConfigurationQuery, GetTokenUsageQuery, ListModelsQuery, ListProvidersQuery
from app.application.features.admin.handlers import (
    ConfigureTenantCommandHandler, GetTenantConfigurationQueryHandler, GetTokenUsageQueryHandler,
    ListModelsQueryHandler, ListProvidersQueryHandler, PutModelCommandHandler, PutProviderCommandHandler,
)
from typing import Annotated
from uuid import UUID

from fastapi import APIRouter, Depends, Path, Request
from fastapi.encoders import jsonable_encoder
from fastapi.responses import JSONResponse

from app.api.dependencies.service_auth import ServiceCall, require_admin_subject, require_service_call
from app.schemas.admin import ModelBody, ProviderBody, TenantConfigurationBody


async def require_admin_call(request: Request, call: ServiceCall = Depends(require_service_call)):
    require_admin_subject(request, call.subject)
    return call


router = APIRouter(prefix="/internal/ai/admin", tags=["Internal AI administration"], dependencies=[Depends(require_admin_call)])
Call = Annotated[ServiceCall, Depends(require_admin_call)]
CodePath = Annotated[str, Path(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")]


def response(call, value):
    return JSONResponse(jsonable_encoder(value), headers={"X-Correlation-Id": call.correlation_id, "Cache-Control": "no-store"})


@router.get("/providers")
async def providers(request: Request, call: Call):
    return response(call, await ListProvidersQueryHandler(request.app.state.database, request.app.state.settings).handle(ListProvidersQuery()))


@router.put("/providers/{provider_code}")
async def provider(provider_code: CodePath, body: ProviderBody, request: Request, call: Call):
    return response(call, await PutProviderCommandHandler(request.app.state.database, request.app.state.settings).handle(PutProviderCommand(provider_code, body)))


@router.get("/models")
async def models(request: Request, call: Call):
    return response(call, await ListModelsQueryHandler(request.app.state.database, request.app.state.settings).handle(ListModelsQuery()))


@router.put("/models/{model_code}")
async def model(model_code: CodePath, body: ModelBody, request: Request, call: Call):
    return response(call, await PutModelCommandHandler(request.app.state.database, request.app.state.settings).handle(PutModelCommand(model_code, body)))


@router.get("/tenants/{tenant_id}/configuration")
async def tenant_configuration(tenant_id: UUID, request: Request, call: Call):
    return response(call, await GetTenantConfigurationQueryHandler(request.app.state.database, request.app.state.settings).handle(GetTenantConfigurationQuery(tenant_id)))


@router.put("/tenants/{tenant_id}/configuration")
async def configure_tenant(tenant_id: UUID, body: TenantConfigurationBody, request: Request, call: Call):
    return response(call, await ConfigureTenantCommandHandler(request.app.state.database, request.app.state.settings).handle(ConfigureTenantCommand(tenant_id, body)))


@router.get("/tenants/{tenant_id}/token-usage")
async def token_usage(tenant_id: UUID, request: Request, call: Call):
    return response(call, await GetTokenUsageQueryHandler(request.app.state.database, request.app.state.settings).handle(GetTokenUsageQuery(tenant_id)))
