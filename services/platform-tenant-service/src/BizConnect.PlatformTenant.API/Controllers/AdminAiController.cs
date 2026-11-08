using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.ResynchronizeAiEntitlements;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TestAiModelConnection;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TestAiProviderConnection;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiProvider;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiProvider;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiUsagePolicy;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetTenantAiUsage;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiModels;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiProviders;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiStatistics;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAvailableAiModels;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiUsagePolicy;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetEngagementModels;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TrainEngagementModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.ActivateEngagementModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.SetEngagementModelThreshold;

using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController, Route("api/admin/platform/ai")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminAiController(IMediator mediator) : ControllerBase
{
    private string Correlation => HttpContext.TraceIdentifier;

    [HttpGet("usage-policy")]
    public async Task<ActionResult<AiUsagePolicyResponse>> UsagePolicy(CancellationToken ct) => Ok(await mediator.Send(new GetAiUsagePolicyQuery(Correlation), ct));
    [HttpPut("usage-policy")]
    public async Task<ActionResult<AiUsagePolicyResponse>> UpdateUsagePolicy(AiUsagePolicyRequest body, CancellationToken ct) => Ok(await mediator.Send(new UpdateAiUsagePolicyCommand(body, Correlation), ct));
    [HttpGet("providers/{code}/available-models")]
    public async Task<ActionResult<AiAvailableModelsResponse>> AvailableModels(string code, CancellationToken ct) => Ok(await mediator.Send(new GetAvailableAiModelsQuery(code, Correlation), ct));
    [HttpDelete("providers/{code}")]
    public async Task<ActionResult<AiDeletionResponse>> DeleteProvider(string code, CancellationToken ct) => Ok(await mediator.Send(new DeleteAiProviderCommand(code, Correlation), ct));
    [HttpDelete("models/{code}")]
    public async Task<ActionResult<AiDeletionResponse>> DeleteModel(string code, [FromQuery] AiModelConnectionRequest query, CancellationToken ct) => Ok(await mediator.Send(new DeleteAiModelCommand(code, query, Correlation), ct));
    [HttpGet("statistics")]
    public async Task<ActionResult<AiStatistics>> Statistics(CancellationToken ct) => Ok(await mediator.Send(new GetAiStatisticsQuery(Correlation), ct));
    [HttpPost("entitlements/sync")]
    public async Task<ActionResult<AiEntitlementResyncResponse>> SyncEntitlements([FromQuery] Guid? tenantId, CancellationToken ct) => Ok(await mediator.Send(new ResynchronizeAiEntitlementsCommand(tenantId), ct));
    [HttpGet("providers")]
    public async Task<ActionResult<IReadOnlyList<AiProviderResponse>>> Providers(CancellationToken ct) => Ok(await mediator.Send(new GetAiProvidersQuery(Correlation), ct));
    [HttpPut("providers/{code}")]
    public async Task<ActionResult<AiProviderResponse>> Provider(string code, AiProviderRequest body, CancellationToken ct) => Ok(await mediator.Send(new UpdateAiProviderCommand(code, body, Correlation), ct));
    [HttpPost("providers/{code}/test")]
    public async Task<ActionResult<AiConnectionResponse>> TestProvider(string code, CancellationToken ct) => Ok(await mediator.Send(new TestAiProviderConnectionCommand(code, Correlation), ct));
    [HttpPost("models/{code}/test")]
    public async Task<ActionResult<AiConnectionResponse>> TestModel(string code, AiModelConnectionRequest body, CancellationToken ct) => Ok(await mediator.Send(new TestAiModelConnectionCommand(code, body, Correlation), ct));
    [HttpGet("models")]
    public async Task<ActionResult<IReadOnlyList<AiModelResponse>>> Models(CancellationToken ct) => Ok(await mediator.Send(new GetAiModelsQuery(Correlation), ct));
    [HttpPut("models/{code}")]
    public async Task<ActionResult<AiModelResponse>> Model(string code, AiModelRequest body, CancellationToken ct) => Ok(await mediator.Send(new UpdateAiModelCommand(code, body, Correlation), ct));
    [HttpGet("tenants/{tenantId:guid}/usage")]
    public async Task<ActionResult<AiTenantUsage>> Usage(Guid tenantId, CancellationToken ct) => Ok(await mediator.Send(new GetTenantAiUsageQuery(tenantId, Correlation), ct));
    // Member non-renewal classifiers: history, training (simulated or uploaded outcomes), activation, alert threshold.
    [HttpGet("engagement-models")]
    public async Task<ActionResult<IReadOnlyList<AiEngagementModelResponse>>> EngagementModels(CancellationToken ct) => Ok(await mediator.Send(new GetEngagementModelsQuery(Correlation), ct));
    [HttpPost("engagement-models/train"), RequestSizeLimit(2_200_000)]
    public async Task<ActionResult<AiEngagementModelResponse>> TrainEngagementModel(AiEngagementTrainRequest body, CancellationToken ct) => Ok(await mediator.Send(new TrainEngagementModelCommand(body, Correlation), ct));
    [HttpPost("engagement-models/{id:guid}/activate")]
    public async Task<ActionResult<AiEngagementModelResponse>> ActivateEngagementModel(Guid id, CancellationToken ct) => Ok(await mediator.Send(new ActivateEngagementModelCommand(id, Correlation), ct));
    [HttpPut("engagement-models/{id:guid}/threshold")]
    public async Task<ActionResult<AiEngagementModelResponse>> EngagementModelThreshold(Guid id, AiEngagementThresholdRequest body, CancellationToken ct) => Ok(await mediator.Send(new SetEngagementModelThresholdCommand(id, body, Correlation), ct));
}
