using BizConnect.PlatformTenant.Application.Features.B2B.Queries.GetReferralCapability;

using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.B2B;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController, Route("api/internal/b2b/tenants/{tenantId:guid}/capabilities/member-referral")]
[Authorize(AuthenticationSchemes = B2BLookupAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class B2BReferralCapabilityController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ReferralCapability>> Get(Guid tenantId, CancellationToken ct)
    {
        if (tenantId == Guid.Empty || User.FindFirst("tenant_id")?.Value != tenantId.ToString("D"))
            return Forbid(B2BLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new GetReferralCapabilityQuery(tenantId), ct));
    }
}
