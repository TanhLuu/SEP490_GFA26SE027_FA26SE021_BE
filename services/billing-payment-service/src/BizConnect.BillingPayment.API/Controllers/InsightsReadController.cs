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


}
