using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetEngagementSignals;
using BizConnect.Insights;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;
// Private, machine-only, metadata-only read projection. Public Gateway blocks /api/internal.
[ApiController,Authorize(AuthenticationSchemes="InsightsRead"),Route("api/internal/insights")]
public sealed class InsightsReadController(ISender mediator):ControllerBase {
 private bool Scope(Guid? tenant)=>InsightEvidenceRequests.MatchesScope(User,tenant);
 [HttpGet("engagement-signals/{companyId:guid}")]
 public async Task<IActionResult> EngagementSignals(Guid companyId,Guid tenantId,DateTimeOffset start,DateTimeOffset end,CancellationToken ct){
  if(!Scope(tenantId))return Forbid("InsightsRead");
  if(!SignalWindow(tenantId,companyId,start,end))return BadRequest();
  return Ok(await mediator.Send(new GetEngagementSignalsQuery(tenantId,companyId,start,end),ct));
 }
 // Any policy window up to a year, in UTC, ending no later than now.
 private static bool SignalWindow(Guid tenant,Guid company,DateTimeOffset start,DateTimeOffset end)=>InsightEvidenceRequests.IsValidSignalWindow(tenant,company,start,end);
}
