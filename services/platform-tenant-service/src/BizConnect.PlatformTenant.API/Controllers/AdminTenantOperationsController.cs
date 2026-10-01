using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/admin/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminTenantOperationsController(ITenantOperationsService service)
    : ControllerBase
{
    [HttpPost("feature-overrides")]
    [ProducesResponseType(typeof(TenantFeatureOverrideResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<TenantFeatureOverrideResponse>> CreateFeatureOverride(Guid tenantId, CreateFeatureOverrideRequest request, CancellationToken cancellationToken) =>
        CreatedAtAction(nameof(GetFeatureOverrides), new { tenantId }, await service.CreateFeatureOverrideAsync(tenantId, request, cancellationToken));

    [HttpGet("feature-overrides")]
    public async Task<ActionResult<IReadOnlyList<TenantFeatureOverrideResponse>>> GetFeatureOverrides(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await service.GetFeatureOverridesAsync(tenantId, cancellationToken));

    [HttpPost("feature-overrides/{overrideId:guid}/expire")]
    public async Task<ActionResult<TenantFeatureOverrideResponse>> ExpireFeatureOverride(Guid tenantId, Guid overrideId, CancellationToken cancellationToken) =>
        Ok(await service.ExpireFeatureOverrideAsync(tenantId, overrideId, cancellationToken));

    [HttpPost("quota-overrides")]
    [ProducesResponseType(typeof(TenantQuotaOverrideResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<TenantQuotaOverrideResponse>> CreateQuotaOverride(Guid tenantId, CreateQuotaOverrideRequest request, CancellationToken cancellationToken) =>
        CreatedAtAction(nameof(GetQuotaOverrides), new { tenantId }, await service.CreateQuotaOverrideAsync(tenantId, request, cancellationToken));

    [HttpGet("quota-overrides")]
    public async Task<ActionResult<IReadOnlyList<TenantQuotaOverrideResponse>>> GetQuotaOverrides(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await service.GetQuotaOverridesAsync(tenantId, cancellationToken));

    [HttpPost("quota-overrides/{overrideId:guid}/expire")]
    public async Task<ActionResult<TenantQuotaOverrideResponse>> ExpireQuotaOverride(Guid tenantId, Guid overrideId, CancellationToken cancellationToken) =>
        Ok(await service.ExpireQuotaOverrideAsync(tenantId, overrideId, cancellationToken));

    [HttpPost("suspend")]
    public async Task<ActionResult<TenantLifecycleResponse>> Suspend(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken) =>
        Ok(await service.SuspendAsync(tenantId, request, cancellationToken));

    [HttpPost("reactivate")]
    public async Task<ActionResult<TenantLifecycleResponse>> Reactivate(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken) =>
        Ok(await service.ReactivateAsync(tenantId, request, cancellationToken));

    [HttpPost("start-closing")]
    public async Task<ActionResult<TenantLifecycleResponse>> StartClosing(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken) =>
        Ok(await service.StartClosingAsync(tenantId, request, cancellationToken));

    [HttpPost("close")]
    public async Task<ActionResult<TenantLifecycleResponse>> Close(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken) =>
        Ok(await service.CloseAsync(tenantId, request, cancellationToken));
}
