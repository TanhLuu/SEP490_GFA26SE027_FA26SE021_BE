using BizConnect.BillingPayment.Application.Features.Insights;
using BizConnect.BillingPayment.Application.Features.Insights.Queries.ReadEngagementPayments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;
// Private, machine-only, metadata-only read projection. Public Gateway blocks /api/internal.
[ApiController, Authorize(AuthenticationSchemes = "InsightsRead"), Route("api/internal/insights")]
public sealed class InsightsReadController(ISender mediator) : ControllerBase
{
    private bool Scope(Guid? tenant) => User.FindFirst("insights.read.tenant")?.Value == (tenant?.ToString("D") ?? "PLATFORM");
    [HttpGet("engagement-signals/{companyId:guid}")]
    public async Task<IActionResult> Engagement(Guid companyId, Guid tenantId, CancellationToken ct)
    {
        if (!Scope(tenantId))
            return Forbid("InsightsRead");
        if (tenantId == Guid.Empty || companyId == Guid.Empty)
            return BadRequest();
        return Ok(await mediator.Send(new ReadEngagementPaymentsQuery(tenantId, companyId), ct));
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
            "invoice-history"
        }.Contains(channel, StringComparer.Ordinal))
            return BadRequest();
        return Ok(await mediator.Send(new ReadInsightEvidenceQuery(tenantId, channel, after, size), ct));
    }
}
