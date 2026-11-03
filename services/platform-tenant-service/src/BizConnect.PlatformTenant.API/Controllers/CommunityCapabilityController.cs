using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetQuotaPolicy;
using BizConnect.PlatformTenant.Application.Features.Community.Queries.GetVotingCapability;

using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.Community.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController, Route("api/internal/community/tenants/{tenantId:guid}/capabilities/voting")]
[Authorize(AuthenticationSchemes = CommunityLookupAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CommunityCapabilityController(IMediator mediator) : ControllerBase
{
    [HttpGet("/api/internal/community/tenants/{tenantId:guid}/operational")]
    public async Task<IActionResult> Operational(Guid tenantId, CancellationToken ct)
    {
        if (tenantId == Guid.Empty || User.FindFirst("tenant_id")?.Value != tenantId.ToString("D"))
            return Forbid(CommunityLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new GetQuotaPolicyQuery(tenantId, "ACTIVE_MEMBERS"), ct));
    }

    [HttpGet]
    public async Task<ActionResult<VotingCapability>> Get(Guid tenantId, CancellationToken ct)
    {
        if (tenantId == Guid.Empty || User.FindFirst("tenant_id")?.Value != tenantId.ToString("D"))
            return Forbid(CommunityLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new GetVotingCapabilityQuery(tenantId), ct));
    }
}
