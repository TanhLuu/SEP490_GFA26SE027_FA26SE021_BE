using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/admin/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminTenantOperationsController(IMediator mediator)
    : ControllerBase
{
    [HttpPost("feature-overrides")]
    [ProducesResponseType(typeof(TenantFeatureOverrideResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<TenantFeatureOverrideResponse>> CreateFeatureOverride(Guid tenantId, CreateFeatureOverrideRequest request, CancellationToken cancellationToken) =>
        CreatedAtAction(nameof(GetFeatureOverrides), new { tenantId }, await mediator.Send(new CQRS.AdminTenantOperations.Commands.CreateFeatureOverride.CreateFeatureOverrideCommand(tenantId, request), cancellationToken));

    [HttpGet("feature-overrides")]
    public async Task<ActionResult<IReadOnlyList<TenantFeatureOverrideResponse>>> GetFeatureOverrides(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminTenantOperations.Queries.GetFeatureOverrides.GetFeatureOverridesQuery(tenantId), cancellationToken));

    [HttpPost("feature-overrides/{overrideId:guid}/expire")]
    public async Task<ActionResult<TenantFeatureOverrideResponse>> ExpireFeatureOverride(Guid tenantId, Guid overrideId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminTenantOperations.Commands.ExpireFeatureOverride.ExpireFeatureOverrideCommand(tenantId, overrideId), cancellationToken));

    [HttpPost("quota-overrides")]
    [ProducesResponseType(typeof(TenantQuotaOverrideResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<TenantQuotaOverrideResponse>> CreateQuotaOverride(Guid tenantId, CreateQuotaOverrideRequest request, CancellationToken cancellationToken) =>
        CreatedAtAction(nameof(GetQuotaOverrides), new { tenantId }, await mediator.Send(new CQRS.AdminTenantOperations.Commands.CreateQuotaOverride.CreateQuotaOverrideCommand(tenantId, request), cancellationToken));

    [HttpGet("quota-overrides")]
    public async Task<ActionResult<IReadOnlyList<TenantQuotaOverrideResponse>>> GetQuotaOverrides(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminTenantOperations.Queries.GetQuotaOverrides.GetQuotaOverridesQuery(tenantId), cancellationToken));

    [HttpPost("quota-overrides/{overrideId:guid}/expire")]
    public async Task<ActionResult<TenantQuotaOverrideResponse>> ExpireQuotaOverride(Guid tenantId, Guid overrideId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminTenantOperations.Commands.ExpireQuotaOverride.ExpireQuotaOverrideCommand(tenantId, overrideId), cancellationToken));

    [HttpPost("suspend")]
    public async Task<ActionResult<TenantLifecycleResponse>> Suspend(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminTenantOperations.Commands.Suspend.SuspendCommand(tenantId, request), cancellationToken));

    [HttpPost("reactivate")]
    public async Task<ActionResult<TenantLifecycleResponse>> Reactivate(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminTenantOperations.Commands.Reactivate.ReactivateCommand(tenantId, request), cancellationToken));

    [HttpPost("start-closing")]
    public async Task<ActionResult<TenantLifecycleResponse>> StartClosing(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminTenantOperations.Commands.StartClosing.StartClosingCommand(tenantId, request), cancellationToken));

    [HttpPost("close")]
    public async Task<ActionResult<TenantLifecycleResponse>> Close(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminTenantOperations.Commands.Close.CloseCommand(tenantId, request), cancellationToken));
}
