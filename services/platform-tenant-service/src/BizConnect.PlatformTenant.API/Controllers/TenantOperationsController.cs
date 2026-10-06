using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantOperationsController(IMediator mediator) : ControllerBase
{
    [HttpGet("entitlements")]
    public async Task<ActionResult<EffectiveEntitlementsResponse>> GetEntitlements(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.TenantOperations.Queries.GetEntitlements.GetEntitlementsQuery(tenantId), cancellationToken));

    [HttpGet("quotas")]
    public async Task<ActionResult<EffectiveQuotasResponse>> GetQuotas(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.TenantOperations.Queries.GetQuotas.GetQuotasQuery(tenantId), cancellationToken));

    [HttpGet("usage")]
    public async Task<ActionResult<IReadOnlyList<TenantUsageResponse>>> GetUsage(
        Guid tenantId,
        [FromQuery] Guid? quotaId,
        [FromQuery] DateTimeOffset? periodStart,
        [FromQuery] DateTimeOffset? periodEnd,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.TenantOperations.Queries.GetUsage.GetUsageQuery(tenantId, quotaId, periodStart, periodEnd), cancellationToken));

    [HttpPost("exports")]
    [ProducesResponseType(typeof(TenantExportPackageResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<TenantExportPackageResponse>> RequestExport(Guid tenantId, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new CQRS.TenantOperations.Commands.RequestExport.RequestExportCommand(tenantId), cancellationToken);
        return CreatedAtAction(nameof(GetExport), new { tenantId, exportPackageId = response.ExportPackageId }, response);
    }

    [HttpGet("exports")]
    public async Task<ActionResult<IReadOnlyList<TenantExportPackageResponse>>> GetExports(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.TenantOperations.Queries.GetExports.GetExportsQuery(tenantId), cancellationToken));

    [HttpGet("exports/{exportPackageId:guid}")]
    public async Task<ActionResult<TenantExportPackageResponse>> GetExport(Guid tenantId, Guid exportPackageId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.TenantOperations.Queries.GetExport.GetExportQuery(tenantId, exportPackageId), cancellationToken));
}
