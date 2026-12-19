using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadEngagementSignals;
using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadMemberOpportunities;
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

    /// <summary>Events, surveys and votes the member can still take part in (titles and dates only).</summary>
    [HttpGet("member-opportunities/{companyId:guid}")]
    public async Task<IActionResult> MemberOpportunities(Guid companyId, Guid tenantId, CancellationToken ct, Guid? membershipId = null, [FromQuery] Guid[]? packageIds = null)
    {
        if (!Scope(tenantId))
            return Forbid("InsightsRead");
        if (tenantId == Guid.Empty || companyId == Guid.Empty || membershipId == Guid.Empty || packageIds is { Length: > 16 } || packageIds?.Contains(Guid.Empty) == true)
            return BadRequest();
        return Ok(await mediator.Send(new ReadMemberOpportunitiesQuery(tenantId, companyId, membershipId, packageIds ?? []), ct));
    }

    // Any policy window up to a year, in UTC, ending no later than now.
    private static bool SignalWindow(Guid tenant, Guid company, DateTimeOffset start, DateTimeOffset end) => tenant != Guid.Empty && company != Guid.Empty && start.Offset == TimeSpan.Zero && end.Offset == TimeSpan.Zero && start < end && end - start <= TimeSpan.FromDays(366) && end <= DateTimeOffset.UtcNow.AddMinutes(1);
}
