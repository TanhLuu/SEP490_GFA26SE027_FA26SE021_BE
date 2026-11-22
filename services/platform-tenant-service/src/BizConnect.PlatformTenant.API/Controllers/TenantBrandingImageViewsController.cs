

using BizConnect.PlatformTenant.API.Authentication;

using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetTenantBrandingImage;

using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

/// <summary>Private preview also works before a subdomain is assigned, and for the platform administrator.</summary>
[ApiController]
[Route("api/tenants/{tenantId:guid}/branding")]
[Authorize(Policy = AuthorizationPolicies.Authenticated)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TenantBrandingImageViewsController(IMediator mediator) : ControllerBase
{
    [HttpGet("logo/view")]
    public async Task<IActionResult> Logo(Guid tenantId, CancellationToken ct) => BrandingImageFiles.View(this, await mediator.Send(new GetTenantBrandingImageQuery(tenantId, false), ct), false);
    [HttpGet("favicon/view")]
    public async Task<IActionResult> Favicon(Guid tenantId, CancellationToken ct) => BrandingImageFiles.View(this, await mediator.Send(new GetTenantBrandingImageQuery(tenantId, true), ct), false);
}
