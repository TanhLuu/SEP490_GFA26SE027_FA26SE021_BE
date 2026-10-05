from typing import Annotated
from uuid import UUID

from fastapi import APIRouter, Depends, Path, Request
from fastapi.encoders import jsonable_encoder
from fastapi.responses import JSONResponse

from app.api.dependencies.service_auth import ServiceCall, require_admin_subject, require_service_call
from app.models import AiModel, AiProvider
from app.schemas.admin import ModelBody, ProviderBody, TenantConfigurationBody
from app.services.admin_configuration import AdminConfiguration
from app.services.token_budget import TokenBudget
from app.services.errors import ErrorCode, ExecutionError


async def require_admin_call(request: Request, call: ServiceCall = Depends(require_service_call)):
    require_admin_subject(request, call.subject)
    return call


router = APIRouter(prefix="/internal/ai/admin", tags=["Internal AI administration"], dependencies=[Depends(require_admin_call)])
Call = Annotated[ServiceCall, Depends(require_admin_call)]
CodePath = Annotated[str, Path(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")]


def service(request):
    if request.app.state.database.sessions is None:
        raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
    return AdminConfiguration(request.app.state.database, request.app.state.settings)


def response(call, value):
    return JSONResponse(jsonable_encoder(value), headers={"X-Correlation-Id": call.correlation_id, "Cache-Control": "no-store"})


@router.get("/providers")
async def providers(request: Request, call: Call):
    return response(call, await service(request).list_metadata(AiProvider))


@router.put("/providers/{provider_code}")
async def provider(provider_code: CodePath, body: ProviderBody, request: Request, call: Call):
    return response(call, await service(request).put_provider(provider_code, body))


@router.get("/models")
async def models(request: Request, call: Call):
    return response(call, await service(request).list_metadata(AiModel))


@router.put("/models/{model_code}")
async def model(model_code: CodePath, body: ModelBody, request: Request, call: Call):
    return response(call, await service(request).put_model(model_code, body))


@router.get("/tenants/{tenant_id}/configuration")
async def tenant_configuration(tenant_id: UUID, request: Request, call: Call):
    return response(call, await service(request).tenant(tenant_id))


@router.put("/tenants/{tenant_id}/configuration")
async def configure_tenant(tenant_id: UUID, body: TenantConfigurationBody, request: Request, call: Call):
    return response(call, await service(request).tenant(tenant_id, body))


@router.get("/tenants/{tenant_id}/token-usage")
async def token_usage(tenant_id: UUID, request: Request, call: Call):
    service(request)  # Same safe missing-database boundary as configuration APIs.
    return response(call, await TokenBudget(request.app.state.database, request.app.state.settings).usage(tenant_id))
