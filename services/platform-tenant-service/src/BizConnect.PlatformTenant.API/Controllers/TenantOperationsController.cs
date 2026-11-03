

using BizConnect.PlatformTenant.Application.Features.TenantOperations;

using BizConnect.PlatformTenant.API.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantOperationsController(MediatR.IMediator service) : ControllerBase
{
    [HttpGet("entitlements")]
    public async Task<ActionResult<EffectiveEntitlementsResponse>> GetEntitlements(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantEffectiveFeatures.GetTenantEffectiveFeaturesQuery(tenantId), cancellationToken));
    [HttpGet("quotas")]
    public async Task<ActionResult<EffectiveQuotasResponse>> GetQuotas(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantEffectiveQuotas.GetTenantEffectiveQuotasQuery(tenantId), cancellationToken));
    [HttpGet("usage")]
    public async Task<ActionResult<IReadOnlyList<TenantUsageResponse>>> GetUsage(Guid tenantId, [FromQuery] Guid? quotaId, [FromQuery] DateTimeOffset? periodStart, [FromQuery] DateTimeOffset? periodEnd, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantUsage.GetTenantUsageQuery(tenantId, quotaId, periodStart, periodEnd), cancellationToken));
}
