using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetQuotaPolicy;

using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController, Route("api/internal/quotas/tenants/{tenantId:guid}/{code}")]
[Authorize(AuthenticationSchemes = "CommunityLookup,CompanyQuota")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalQuotaController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<QuotaPolicy>> Get(Guid tenantId, string code, CancellationToken ct)
    {
        var subject = User.FindFirst("sub")?.Value;
        if (tenantId == Guid.Empty || User.FindFirst("tenant_id")?.Value != tenantId.ToString("D") || !(subject == "community-event-service" && code == ImplementedCatalog.EventsPerMonth || subject == "company-membership-service" && code is ImplementedCatalog.ActiveMembers or ImplementedCatalog.AiQuestionsPerMemberMonth))
            return Forbid();
        return Ok(await mediator.Send(new GetQuotaPolicyQuery(tenantId, code), ct));
    }
}
