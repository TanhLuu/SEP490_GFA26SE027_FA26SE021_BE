using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController, Route("api/admin/platform/overview")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlatformOverviewController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PlatformOverview>> Get(CancellationToken ct) =>
        Ok(await mediator.Send(new PlatformOverviewQuery(), ct));
}
