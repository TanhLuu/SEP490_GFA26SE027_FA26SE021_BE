using BizConnect.CompanyMembership.Application.Features.Insights;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementMembers;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementSignals;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadInsightEvidence;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadInsightSnapshot;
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

    [HttpGet("snapshot")]
    public async Task<IActionResult> Snapshot(Guid? tenantId, DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        if (!Scope(tenantId))
            return Forbid("InsightsRead");
        if (tenantId is null || tenantId == Guid.Empty || start.Offset != TimeSpan.Zero || end.Offset != TimeSpan.Zero || !BizConnect.Time.VietnamTime.IsDayStart(start) || end - start != TimeSpan.FromDays(1) || start > DateTimeOffset.UtcNow)
            return BadRequest();
        return Ok(await mediator.Send(new ReadInsightSnapshotQuery(tenantId, start, end), ct));
    }

    [HttpGet("evidence")]
    public async Task<IActionResult> Evidence(Guid? tenantId, string channel, CancellationToken ct, Guid? after = null, int size = 100)
    {
        if (!Scope(tenantId))
            return Forbid("InsightsRead");
        if (tenantId is null || tenantId == Guid.Empty || after == Guid.Empty || size is < 1 or > 100 || !new[]
        {
            "membership-history"
        }.Contains(channel, StringComparer.Ordinal))
            return BadRequest();
        return Ok(await mediator.Send(new ReadInsightEvidenceQuery(tenantId, channel, after, size), ct));
    }
}
