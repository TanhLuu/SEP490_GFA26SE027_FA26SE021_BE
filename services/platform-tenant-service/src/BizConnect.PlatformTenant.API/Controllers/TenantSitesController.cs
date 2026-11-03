

using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSite;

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
    public async Task<IActionResult> Logo(string subdomain, CancellationToken ct) => BrandingImageFiles.View(this, await mediator.Send(new BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetPublicTenantBrandingImage.GetPublicTenantBrandingImageQuery(subdomain, false), ct), true);
    [HttpGet("{subdomain}/favicon")]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> Favicon(string subdomain, CancellationToken ct) => BrandingImageFiles.View(this, await mediator.Send(new BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetPublicTenantBrandingImage.GetPublicTenantBrandingImageQuery(subdomain, true), ct), true);
}
