

using BizConnect.PlatformTenant.Application.Features.Tenants;

using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantWorkspaceController(IMediator mediator) : ControllerBase
{
    [HttpGet("profile")]
    [ProducesResponseType<TenantProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantProfileResponse>> GetProfile(Guid tenantId, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.TenantWorkspace.Queries.GetTenantProfile.GetTenantProfileQuery(tenantId), cancellationToken));
    [HttpPut("profile")]
    [ProducesResponseType<TenantProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantProfileResponse>> UpdateProfile(Guid tenantId, UpdateTenantProfileRequest request, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.TenantWorkspace.Commands.UpdateTenantProfile.UpdateTenantProfileCommand(tenantId, request), cancellationToken));
    [HttpGet("branding")]
    [ProducesResponseType<TenantBrandingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantBrandingResponse>> GetBranding(Guid tenantId, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.TenantWorkspace.Queries.GetTenantBranding.GetTenantBrandingQuery(tenantId), cancellationToken));
    [HttpPut("branding")]
    [ProducesResponseType<TenantBrandingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantBrandingResponse>> UpdateBranding(Guid tenantId, UpdateTenantBrandingRequest request, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.TenantWorkspace.Commands.UpdateTenantBranding.UpdateTenantBrandingCommand(tenantId, request), cancellationToken));
}
