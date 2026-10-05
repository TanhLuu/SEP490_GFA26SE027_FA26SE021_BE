using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/tenants/{tenantId:guid}/feature-settings")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
public sealed class TenantFeatureSettingsController(ITenantOperationsService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<EffectiveEntitlementsResponse>> Get(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await service.GetFeatureSettingsAsync(tenantId, cancellationToken));

    [HttpPut("{featureCode}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EffectiveFeatureResponse>> Set(Guid tenantId, string featureCode,
        UpdateTenantFeaturePreferenceRequest request, CancellationToken cancellationToken) =>
        Ok(await service.SetFeaturePreferenceAsync(tenantId, featureCode, request, cancellationToken));
}
