using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetSupportRecipients;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.IAM.API.Controllers;

// Machine-only account IDs. No emails, credentials or cross-tenant profiles are exposed.
[ApiController, Route("api/internal/platform-tenant/support-recipients")]
[Authorize(AuthenticationSchemes = PlatformSupportRecipientsAuthentication.SchemeName)]
public sealed class PlatformSupportRecipientsController(ISender mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(string side, CancellationToken ct, Guid? tenantId = null, Guid? companyId = null)
    {
        // A company request only ever notifies the platform side; its token is bound to that company.
        var subject = tenantId ?? companyId;
        if (subject is null || subject == Guid.Empty || tenantId is not null && companyId is not null
            || User.FindFirst("tenant_id")?.Value != subject.Value.ToString("D") || side is not ("AA" or "SA") || side == "AA" && tenantId is null)
            return Forbid(PlatformSupportRecipientsAuthentication.SchemeName);
        return Ok(new { accountIds = await mediator.Send(new GetSupportRecipientsQuery(side, tenantId), ct) });
    }
}
