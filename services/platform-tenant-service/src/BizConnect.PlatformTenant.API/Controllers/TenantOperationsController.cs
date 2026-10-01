using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantOperationsController(ITenantOperationsService service) : ControllerBase
{
    [HttpGet("entitlements")]
    public async Task<ActionResult<EffectiveEntitlementsResponse>> GetEntitlements(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await service.GetEffectiveFeaturesAsync(tenantId, cancellationToken));

    [HttpGet("quotas")]
    public async Task<ActionResult<EffectiveQuotasResponse>> GetQuotas(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await service.GetEffectiveQuotasAsync(tenantId, cancellationToken));

    [HttpGet("usage")]
    public async Task<ActionResult<IReadOnlyList<TenantUsageResponse>>> GetUsage(
        Guid tenantId,
        [FromQuery] Guid? quotaId,
        [FromQuery] DateTimeOffset? periodStart,
        [FromQuery] DateTimeOffset? periodEnd,
        CancellationToken cancellationToken) =>
        Ok(await service.GetUsageAsync(tenantId, quotaId, periodStart, periodEnd, cancellationToken));

    [HttpPost("exports")]
    [ProducesResponseType(typeof(TenantExportPackageResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<TenantExportPackageResponse>> RequestExport(Guid tenantId, CancellationToken cancellationToken)
    {
        var response = await service.RequestExportAsync(tenantId, cancellationToken);
        return CreatedAtAction(nameof(GetExport), new { tenantId, exportPackageId = response.ExportPackageId }, response);
    }

    [HttpGet("exports")]
    public async Task<ActionResult<IReadOnlyList<TenantExportPackageResponse>>> GetExports(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await service.GetExportsAsync(tenantId, cancellationToken));

    [HttpGet("exports/{exportPackageId:guid}")]
    public async Task<ActionResult<TenantExportPackageResponse>> GetExport(Guid tenantId, Guid exportPackageId, CancellationToken cancellationToken) =>
        Ok(await service.GetExportAsync(tenantId, exportPackageId, cancellationToken));
}
