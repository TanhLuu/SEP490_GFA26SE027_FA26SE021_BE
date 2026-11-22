from app.features.admin_configuration.commands import DeleteModelCommand, DeleteProviderCommand, PutModelCommand, PutProviderCommand, TestConnectionCommand
from app.features.admin_configuration.queries import GetTenantUsageQuery, GetTenantsUsageQuery, AvailableModelsQuery, GetStatisticsQuery, ListModelsQuery, ListProvidersQuery
from app.features.admin_configuration.handlers import (
    GetTenantUsageQueryHandler, GetTenantsUsageQueryHandler, AvailableModelsQueryHandler,
    ListModelsQueryHandler, ListProvidersQueryHandler, PutModelCommandHandler, PutProviderCommandHandler,
    GetStatisticsQueryHandler, TestConnectionCommandHandler,
    DeleteModelCommandHandler, DeleteProviderCommandHandler,
)
from typing import Annotated
from uuid import UUID

from fastapi import APIRouter, Depends, Path, Query, Request
from fastapi.encoders import jsonable_encoder
from fastapi.responses import JSONResponse

from app.api.dependencies.service_auth import ServiceCall, require_admin_subject, require_service_call
from app.features.admin_configuration.schemas import ModelBody, ProviderBody, ModelConnectionBody
from app.features.entitlement.usage_policy_schemas import UsagePolicyChange
from app.features.entitlement.usage_policy import UsagePolicyService
from app.features.engagement.commands import ActivateEngagementModelCommand, DeleteEngagementModelCommand, SetEngagementThresholdCommand, TrainEngagementModelCommand
from app.features.engagement.handlers import (ActivateEngagementModelCommandHandler, ListEngagementModelsQueryHandler, SetEngagementThresholdCommandHandler,
    TrainEngagementModelCommandHandler, DeleteEngagementModelCommandHandler)
from app.features.engagement.model_administration import ThresholdBody, TrainBody
from app.features.engagement.queries import ListEngagementModelsQuery


async def require_admin_call(request: Request, call: ServiceCall = Depends(require_service_call)):
    require_admin_subject(request, call.subject)
    return call


router = APIRouter(prefix="/internal/ai/admin", tags=["Internal AI administration"], dependencies=[Depends(require_admin_call)])
Call = Annotated[ServiceCall, Depends(require_admin_call)]
CodePath = Annotated[str, Path(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")]
ProviderQuery = Annotated[str, Query(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")]
# Not "tenant_id": that query name scopes the request to one association.
TenantIds = Annotated[list[UUID], Query(min_length=1, max_length=100)]


@router.get('/usage-policy')
async def usage_policy(request: Request, call: Call):
    return response(call, await UsagePolicyService(request.app.state.database, request.app.state.settings).get())


@router.put('/usage-policy')
async def update_usage_policy(body: UsagePolicyChange, request: Request, call: Call):
    return response(call, await UsagePolicyService(request.app.state.database, request.app.state.settings).change(body))



@router.delete("/providers/{provider_code}")
async def delete_provider(provider_code: CodePath, request: Request, call: Call):
    return response(call, await DeleteProviderCommandHandler(request.app.state.database, request.app.state.settings).handle(DeleteProviderCommand(provider_code)))


@router.delete("/models/{model_code}")
async def delete_model(model_code: CodePath, provider_code: ProviderQuery, request: Request, call: Call):
    return response(call, await DeleteModelCommandHandler(request.app.state.database, request.app.state.settings).handle(DeleteModelCommand(provider_code, model_code)))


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



@router.get("/statistics")
async def statistics(request: Request, call: Call):
    return response(call, await GetStatisticsQueryHandler(request.app.state.database, request.app.state.settings).handle(GetStatisticsQuery()))


@router.get('/tenants/usage')
async def tenants_usage(tenant_ids: TenantIds, request: Request, call: Call):
    return response(call, await GetTenantsUsageQueryHandler(request.app.state.database, request.app.state.settings).handle(GetTenantsUsageQuery(tuple(tenant_ids))))


@router.get('/tenants/{tenant_id}/usage')
async def usage(tenant_id: UUID, request: Request, call: Call):
    return response(call, await GetTenantUsageQueryHandler(request.app.state.database, request.app.state.settings).handle(GetTenantUsageQuery(tenant_id)))


# Member non-renewal classifiers (Logistic Regression / Random Forest).
@router.get("/engagement-models")
async def engagement_models(request: Request, call: Call):
    return response(call, await ListEngagementModelsQueryHandler(request.app.state.database).handle(ListEngagementModelsQuery()))


@router.post("/engagement-models/train")
async def train_engagement_model(body: TrainBody, request: Request, call: Call):
    return response(call, await TrainEngagementModelCommandHandler(request.app.state.database).handle(TrainEngagementModelCommand(body)))


@router.post("/engagement-models/{model_id}/activate")
async def activate_engagement_model(model_id: UUID, request: Request, call: Call):
    return response(call, await ActivateEngagementModelCommandHandler(request.app.state.database).handle(ActivateEngagementModelCommand(model_id)))


@router.put("/engagement-models/{model_id}/threshold")
async def engagement_model_threshold(model_id: UUID, body: ThresholdBody, request: Request, call: Call):
    return response(call, await SetEngagementThresholdCommandHandler(request.app.state.database).handle(SetEngagementThresholdCommand(model_id, body)))


@router.delete("/engagement-models/{model_id}")
async def delete_engagement_model(model_id: UUID, request: Request, call: Call):
    return response(call, await DeleteEngagementModelCommandHandler(request.app.state.database).handle(DeleteEngagementModelCommand(model_id)))
