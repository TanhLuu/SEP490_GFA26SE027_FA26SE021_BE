using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementMembers;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementSignals;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementRenewalOutcomes;
namespace BizConnect.CompanyMembership.API.Controllers;
// Private, machine-only, metadata-only read projection. Public Gateway blocks /api/internal.
[ApiController, Authorize(AuthenticationSchemes = "InsightsRead"), Route("api/internal/insights")]
public sealed class InsightsReadController(ISender mediator) : ControllerBase
{
    private bool Scope(Guid? tenant) => User.FindFirst("insights.read.tenant")?.Value == (tenant?.ToString("D") ?? "PLATFORM");
    [HttpGet("engagement-signals/{companyId:guid}")]
    public async Task<IActionResult> EngagementSignals(Guid companyId, Guid tenantId, DateTimeOffset start, DateTimeOffset end, CancellationToken ct, int expiringWithinDays = 30)
    {
        if (!Scope(tenantId))
            return Forbid("InsightsRead");
        if (tenantId == Guid.Empty || companyId == Guid.Empty || start.Offset != TimeSpan.Zero || end.Offset != TimeSpan.Zero || start >= end || end - start > TimeSpan.FromDays(366) || end > DateTimeOffset.UtcNow.AddMinutes(1) || expiringWithinDays is < 0 or > 366)
            return BadRequest();
        return Ok(await mediator.Send(new ReadEngagementSignalsQuery(tenantId, companyId, start, end, expiringWithinDays), ct));
    }

    [HttpGet("engagement-renewal-outcomes")]
    public async Task<IActionResult> RenewalOutcomes(Guid tenantId, DateTimeOffset since, DateTimeOffset asOf,
        CancellationToken ct, Guid? after = null, int size = 200)
    {
        if (!Scope(tenantId)) return Forbid("InsightsRead");
        if (tenantId == Guid.Empty || after == Guid.Empty || size is < 1 or > 200 || since.Offset != TimeSpan.Zero
            || asOf.Offset != TimeSpan.Zero || since >= asOf || asOf - since > TimeSpan.FromDays(731)
            || asOf > DateTimeOffset.UtcNow.AddMinutes(1)) return BadRequest();
        return Ok(await mediator.Send(new ReadEngagementRenewalOutcomesQuery(tenantId, since, asOf, after, size), ct));
    }

    // tenantId omitted = every association; only a PLATFORM-scoped Insights token may ask for that.
    [HttpGet("engagement-members")]
    public async Task<IActionResult> EngagementMembers(Guid? tenantId, CancellationToken ct, Guid? after = null, int size = 200)
    {
        if (!Scope(tenantId))
            return Forbid("InsightsRead");
        if (tenantId == Guid.Empty || after == Guid.Empty || size is < 1 or > 500)
            return BadRequest();
        return Ok(await mediator.Send(new ReadEngagementMembersQuery(tenantId, after, size), ct));
    }


}
