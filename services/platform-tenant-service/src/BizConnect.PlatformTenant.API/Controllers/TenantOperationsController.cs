

using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Application.Features.TenantUsage.Queries.GetTenantAiUsage;

using BizConnect.PlatformTenant.API.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantOperationsController(MediatR.IMediator service) : ControllerBase
{
    [HttpGet("quotas")]
    public async Task<ActionResult<EffectiveQuotasResponse>> GetQuotas(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantEffectiveQuotas.GetTenantEffectiveQuotasQuery(tenantId), cancellationToken));

    /// <summary>Member questions and AI explanations used this month, read live from the services that count them.</summary>
    [HttpGet("ai-usage")]
    public async Task<ActionResult<TenantAiUsageResponse>> GetAiUsage(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new GetTenantAiUsageQuery(tenantId), cancellationToken));
}
