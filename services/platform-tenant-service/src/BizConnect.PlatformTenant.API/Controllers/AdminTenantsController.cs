

using BizConnect.PlatformTenant.Application.Features.Tenants.Commands.CreateManagedTenant;

using BizConnect.PlatformTenant.Application.Features.Tenants;

using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/admin/tenants")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminTenantsController(IMediator mediator) : ControllerBase
{
    [HttpGet("names")]
    public Task<IReadOnlyList<TenantNameResponse>> Names([FromQuery] Guid[] tenantIds, CancellationToken ct) =>
        mediator.Send(new CQRS.Tenants.Queries.GetTenantNames.GetTenantNamesQuery(tenantIds), ct);

    [HttpPost]
    public async Task<ActionResult<ManagedTenantCreated>> Create(CreateManagedTenantRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new CreateManagedTenantCommand(request), ct);
        return CreatedAtAction(nameof(GetById), new { tenantId = result.TenantId }, result);
    }

    [HttpGet]
    [ProducesResponseType<PagedResponse<TenantSummaryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResponse<TenantSummaryResponse>>> GetPage([FromQuery] TenantStatus[]? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default, [FromQuery] string? search = null) => Ok(await mediator.Send(new CQRS.Tenants.Queries.GetTenants.GetTenantsQuery(status ?? [], page, pageSize, search), cancellationToken));
    [HttpGet("{tenantId:guid}")]
    [ProducesResponseType<TenantDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TenantDetailResponse>> GetById(Guid tenantId, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.Tenants.Queries.GetTenant.GetTenantQuery(tenantId), cancellationToken));
    [HttpPost("{tenantId:guid}/complete-provisioning")]
    [ProducesResponseType<TenantActivationResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantActivationResult>> CompleteProvisioning(Guid tenantId, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.TenantProvisioning.Commands.CompleteTenantProvisioning.CompleteTenantProvisioningCommand(tenantId), cancellationToken));
}
