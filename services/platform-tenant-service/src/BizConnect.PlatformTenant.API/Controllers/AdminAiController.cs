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
    [HttpGet("providers")]
    public async Task<ActionResult<IReadOnlyList<AiProviderResponse>>> Providers(CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.Providers, null, Correlation), ct));
    [HttpPut("providers/{code}")]
    public async Task<ActionResult<AiProviderResponse>> Provider(string code, AiProviderRequest body, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.PutProvider, code, null, body, Correlation), ct));
    [HttpGet("models")]
    public async Task<ActionResult<IReadOnlyList<AiModelResponse>>> Models(CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.Models, null, Correlation), ct));
    [HttpPut("models/{code}")]
    public async Task<ActionResult<AiModelResponse>> Model(string code, AiModelRequest body, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.PutModel, code, null, body, Correlation), ct));
    [HttpGet("tenants/{tenantId:guid}/configuration")]
    public async Task<ActionResult<AiTenantResponse>> Tenant(Guid tenantId, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.Tenant, tenantId, Correlation), ct));
    [HttpPut("tenants/{tenantId:guid}/configuration")]
    public async Task<ActionResult<AiTenantResponse>> Tenant(Guid tenantId, AiTenantRequest body, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminCommand(AiAdminOperation.PutTenant, null, tenantId, body, Correlation), ct));
    [HttpGet("tenants/{tenantId:guid}/token-usage")]
    public async Task<ActionResult<AiTokenUsage>> Usage(Guid tenantId, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAdminQuery(AiAdminOperation.TokenUsage, tenantId, Correlation), ct));
}
