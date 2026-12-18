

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
    [HttpGet("quotas")]
    public async Task<ActionResult<EffectiveQuotasResponse>> GetQuotas(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantEffectiveQuotas.GetTenantEffectiveQuotasQuery(tenantId), cancellationToken));
}
