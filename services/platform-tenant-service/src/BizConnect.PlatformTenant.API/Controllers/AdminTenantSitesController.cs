
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSubdomain;

using BizConnect.PlatformTenant.Application.Features.TenantSites.Commands.SetTenantSubdomain;

using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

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
