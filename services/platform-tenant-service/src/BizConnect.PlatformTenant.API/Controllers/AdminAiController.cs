using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiRuntime;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiRuntime;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TestAiModelConnection;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TestAiProviderConnection;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiProvider;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiProvider;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiTenantUsage;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiModels;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiProviders;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAvailableAiModels;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetEngagementModel;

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

    [HttpGet("providers/{code}/available-models")]
    public async Task<ActionResult<AiAvailableModelsResponse>> AvailableModels(string code, CancellationToken ct) => Ok(await mediator.Send(new GetAvailableAiModelsQuery(code, Correlation), ct));
    [HttpDelete("providers/{code}")]
    public async Task<ActionResult<AiDeletionResponse>> DeleteProvider(string code, CancellationToken ct) => Ok(await mediator.Send(new DeleteAiProviderCommand(code, Correlation), ct));
    [HttpDelete("models/{code}")]
    public async Task<ActionResult<AiDeletionResponse>> DeleteModel(string code, [FromQuery] AiModelConnectionRequest query, CancellationToken ct) => Ok(await mediator.Send(new DeleteAiModelCommand(code, query, Correlation), ct));
    [HttpGet("runtime")]
    public async Task<ActionResult<AiRuntimeStatus>> Runtime(CancellationToken ct) => Ok(await mediator.Send(new GetAiRuntimeQuery(Correlation), ct));
    [HttpPut("runtime")]
    public async Task<ActionResult<AiRuntimeStatus>> UpdateRuntime(AiRuntimeSelectionRequest body, CancellationToken ct) => Ok(await mediator.Send(new UpdateAiRuntimeCommand(body, Correlation), ct));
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
    // Statistics table: associations with this month's member questions and member analyses.
    [HttpGet("tenant-usage")]
    public async Task<ActionResult<AiTenantUsagePage>> TenantUsage([FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? search = null, CancellationToken ct = default) =>
        Ok(await mediator.Send(new GetAiTenantUsageQuery(page, pageSize, search, Correlation), ct));
    // The member non-renewal classifier, trained offline and shipped with the AI service.
    [HttpGet("engagement-model")]
    public async Task<ActionResult<AiEngagementModelResponse>> EngagementModel(CancellationToken ct) => Ok(await mediator.Send(new GetEngagementModelQuery(Correlation), ct));
}
