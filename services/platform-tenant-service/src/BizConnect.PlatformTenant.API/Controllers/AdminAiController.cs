using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.AiAdministration;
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
    [HttpGet("cache")]
    public async Task<ActionResult<AiCacheStatus>> CacheStatus(CancellationToken ct, Guid? tenantId = null) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.CacheStatus, tenantId, Correlation), ct));
    [HttpPost("cache/reset")]
    public async Task<ActionResult<AiCacheResetResponse>> ResetCache(AiCacheResetRequest body, CancellationToken ct, Guid? tenantId = null) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.ResetCache, null, tenantId, body, Correlation), ct));
    [HttpGet("usage-policy")]
    public async Task<ActionResult<AiUsagePolicyResponse>> UsagePolicy(CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.UsagePolicy, null, Correlation), ct));
    [HttpPut("usage-policy")]
    public async Task<ActionResult<AiUsagePolicyResponse>> UpdateUsagePolicy(AiUsagePolicyRequest body, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.PutUsagePolicy, null, null, body, Correlation), ct));
    [HttpPost("tenants/{tenantId:guid}/token-usage/reset")]
    public async Task<ActionResult<AiTokenResetResponse>> ResetTenantTokens(Guid tenantId, AiTokenResetRequest body, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.ResetTokens, null, tenantId, body, Correlation), ct));
    [HttpPost("token-usage/reset")]
    public async Task<ActionResult<AiTokenResetResponse>> ResetAllTokens(AiTokenResetRequest body, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.ResetTokens, null, null, body, Correlation), ct));
    [HttpGet("providers/{code}/available-models")]
    public async Task<ActionResult<AiAvailableModelsResponse>> AvailableModels(string code, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.AvailableModels, null, Correlation, code), ct));
    [HttpDelete("providers/{code}")]
    public async Task<ActionResult<AiDeletionResponse>> DeleteProvider(string code, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.DeleteProvider, code, null, new { }, Correlation), ct));
    [HttpDelete("models/{code}")]
    public async Task<ActionResult<AiDeletionResponse>> DeleteModel(string code, [FromQuery] AiModelConnectionRequest query, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.DeleteModel, code, null, query, Correlation), ct));
    [HttpGet("statistics")]
    public async Task<ActionResult<AiStatistics>> Statistics(CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.Statistics, null, Correlation), ct));
    [HttpGet("adapters")]
    public async Task<ActionResult<IReadOnlyList<AiAdapterResponse>>> Adapters(CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.Adapters, null, Correlation), ct));
    [HttpPost("entitlements/sync")]
    public async Task<ActionResult<AiEntitlementResyncResponse>> SyncEntitlements([FromQuery] Guid? tenantId, CancellationToken ct) =>
        Ok(await mediator.Send(new AiEntitlementResyncCommand(tenantId), ct));
    [HttpGet("providers")]
    public async Task<ActionResult<IReadOnlyList<AiProviderResponse>>> Providers(CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.Providers, null, Correlation), ct));
    [HttpPut("providers/{code}")]
    public async Task<ActionResult<AiProviderResponse>> Provider(string code, AiProviderRequest body, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.PutProvider, code, null, body, Correlation), ct));
    [HttpPost("providers/{code}/test")]
    public async Task<ActionResult<AiConnectionResponse>> TestProvider(string code, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.TestProvider, code, null, new { }, Correlation), ct));
    [HttpPost("models/{code}/test")]
    public async Task<ActionResult<AiConnectionResponse>> TestModel(string code, AiModelConnectionRequest body, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.TestModel, code, null, body, Correlation), ct));
    [HttpGet("models")]
    public async Task<ActionResult<IReadOnlyList<AiModelResponse>>> Models(CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.Models, null, Correlation), ct));
    [HttpPut("models/{code}")]
    public async Task<ActionResult<AiModelResponse>> Model(string code, AiModelRequest body, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.PutModel, code, null, body, Correlation), ct));
    [HttpGet("tenants/{tenantId:guid}/model-policy")]
    public async Task<ActionResult<AiTenantModelPolicy>> TenantModels(Guid tenantId, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.TenantModelPolicy, tenantId, Correlation), ct));
    [HttpGet("tenants/{tenantId:guid}/token-usage")]
    public async Task<ActionResult<AiTokenUsage>> Usage(Guid tenantId, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.TokenUsage, tenantId, Correlation), ct));
}
