using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
/// <summary>Anonymous: the Web resolves `<subdomain>.<base domain>` to an association before sign-in (name and colors only).</summary>
[ApiController]
[Route("api/public/tenant-sites")]
[AllowAnonymous]
[ResponseCache(Duration = 60, Location = ResponseCacheLocation.Any)]
public sealed class PublicTenantSitesController(IMediator mediator) : ControllerBase
{
    [HttpGet("{subdomain}")]
    public Task<TenantSiteView> Get(string subdomain, CancellationToken ct) => mediator.Send(new GetTenantSiteQuery(subdomain), ct);
    [HttpGet("{subdomain}/logo")]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> Logo(string subdomain, CancellationToken ct) => BrandingImageFiles.View(this, await mediator.Send(new BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetPublicBrandingImage.GetPublicBrandingImageQuery(subdomain, false), ct), true);
    [HttpGet("{subdomain}/favicon")]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> Favicon(string subdomain, CancellationToken ct) => BrandingImageFiles.View(this, await mediator.Send(new BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetPublicBrandingImage.GetPublicBrandingImageQuery(subdomain, true), ct), true);
}

/// <summary>Super Admin assigns or clears an association's portal subdomain.</summary>
[ApiController]
[Route("api/admin/tenants/{tenantId:guid}/site")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminTenantSitesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<TenantSubdomainView> Get(Guid tenantId, CancellationToken ct) => mediator.Send(new GetTenantSubdomainQuery(tenantId), ct);
    [HttpPut]
    public Task<TenantSubdomainView> Set(Guid tenantId, SetTenantSubdomainRequest request, CancellationToken ct) => mediator.Send(new SetTenantSubdomainCommand(tenantId, request), ct);
}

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
