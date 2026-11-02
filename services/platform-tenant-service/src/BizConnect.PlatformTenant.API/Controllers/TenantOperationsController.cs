using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantOperationsController(MediatR.IMediator service) : ControllerBase
{
    [HttpGet("entitlements")]
    public async Task<ActionResult<EffectiveEntitlementsResponse>> GetEntitlements(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.TenantOperationsGetEffectiveFeatures.TenantOperationsGetEffectiveFeaturesQuery(tenantId), cancellationToken));
    [HttpGet("quotas")]
    public async Task<ActionResult<EffectiveQuotasResponse>> GetQuotas(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.TenantOperationsGetEffectiveQuotas.TenantOperationsGetEffectiveQuotasQuery(tenantId), cancellationToken));
    [HttpGet("usage")]
    public async Task<ActionResult<IReadOnlyList<TenantUsageResponse>>> GetUsage(Guid tenantId, [FromQuery] Guid? quotaId, [FromQuery] DateTimeOffset? periodStart, [FromQuery] DateTimeOffset? periodEnd, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.TenantOperationsGetUsage.TenantOperationsGetUsageQuery(tenantId, quotaId, periodStart, periodEnd), cancellationToken));
}
