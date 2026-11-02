using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadInsightSnapshot;
using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadInsightEvidence;
using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadEngagementSignals;
using BizConnect.CommunityEvent.Application.Features.Insights;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BizConnect.CommunityEvent.API.Controllers;
// Private, machine-only, metadata-only read projection. Public Gateway blocks /api/internal.
[ApiController, Authorize(AuthenticationSchemes = "InsightsRead"), Route("api/internal/insights")]
public sealed class InsightsReadController(ISender mediator) : ControllerBase
{
    private bool Scope(Guid? tenant) => User.FindFirst("insights.read.tenant")?.Value == (tenant?.ToString("D") ?? "PLATFORM");
    [HttpGet("engagement-signals/{companyId:guid}")]
    public async Task<IActionResult> EngagementSignals(Guid companyId, Guid tenantId, DateTimeOffset start, DateTimeOffset end, CancellationToken ct, Guid? membershipId = null, [FromQuery] string? membershipPeriods = null)
    {
        if (!Scope(tenantId))
            return Forbid("InsightsRead");
        if (!SignalWindow(tenantId, companyId, start, end) || membershipId == Guid.Empty)
            return BadRequest();
        EngagementMembershipPeriod[] periods;
        try
        {
            if (membershipPeriods?.Length > 16384)
                return BadRequest();
            periods = membershipPeriods is null ? [] : JsonSerializer.Deserialize<EngagementMembershipPeriod[]>(membershipPeriods, new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues: false) }, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 4 }) ?? [];
        }
        catch (JsonException)
        {
            return BadRequest();
        }

        if (periods.Length > 64 || periods.Any(p => p is null || p.PackageId == Guid.Empty || p.Start.Offset != TimeSpan.Zero || p.End.Offset != TimeSpan.Zero || p.Start < start || p.End > end || p.Start >= p.End))
            return BadRequest();
        return Ok(await mediator.Send(new ReadEngagementSignalsQuery(tenantId, companyId, start, end, membershipId, periods), ct));
    }

    // Any policy window up to a year, in UTC, ending no later than now.
    private static bool SignalWindow(Guid tenant, Guid company, DateTimeOffset start, DateTimeOffset end) => tenant != Guid.Empty && company != Guid.Empty && start.Offset == TimeSpan.Zero && end.Offset == TimeSpan.Zero && start < end && end - start <= TimeSpan.FromDays(366) && end <= DateTimeOffset.UtcNow.AddMinutes(1);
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
            "event-created",
            "attendance"
        }.Contains(channel, StringComparer.Ordinal))
            return BadRequest();
        return Ok(await mediator.Send(new ReadInsightEvidenceQuery(tenantId, channel, after, size), ct));
    }
}
