

using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantLanding;

using BizConnect.PlatformTenant.Application.Features.TenantSites.Commands.SaveTenantLanding;

using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

/// <summary>An association chooses which sections its public portal page shows (branding permissions).</summary>
[ApiController]
[Route("api/tenants/{tenantId:guid}/landing")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TenantLandingController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<LandingSettingsView> Get(Guid tenantId, CancellationToken ct) => mediator.Send(new GetTenantLandingQuery(tenantId), ct);
    [HttpPut]
    public Task<LandingSettingsView> Save(Guid tenantId, UpdateLandingSettingsRequest request, CancellationToken ct) => mediator.Send(new SaveTenantLandingCommand(tenantId, request), ct);
}
