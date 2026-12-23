using BizConnect.Insights;
using BizConnect.PlatformTenant.API.Security;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.Tenants.Queries.GetTenantNames;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

/// <summary>Association names for the Super Admin's exported activity log (Insights service only, platform scope).</summary>
[ApiController, Route("api/internal/insights/association-names")]
[Authorize(AuthenticationSchemes = InsightsReadAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalInsightsController(ISender mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Names([FromQuery] Guid[] ids, CancellationToken ct)
    {
        if (!InsightEvidenceRequests.MatchesScope(User, null)) return Forbid(InsightsReadAuthentication.SchemeName);
        return Ok(await mediator.Send(new GetTenantNamesQuery(ids), ct));
    }
}
