using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetEngagementSignals;
using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetMemberTradeOpportunities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;
// Private, machine-only, metadata-only read projection. Public Gateway blocks /api/internal.
[ApiController,Authorize(AuthenticationSchemes="InsightsRead"),Route("api/internal/insights")]
public sealed class InsightsReadController(ISender mediator):ControllerBase {
 private bool Scope(Guid? tenant)=>User.FindFirst("insights.read.tenant")?.Value==(tenant?.ToString("D")??"PLATFORM");
 [HttpGet("engagement-signals/{companyId:guid}")]
 public async Task<IActionResult> EngagementSignals(Guid companyId,Guid tenantId,DateTimeOffset start,DateTimeOffset end,CancellationToken ct){
  if(!Scope(tenantId))return Forbid("InsightsRead");
  if(!SignalWindow(tenantId,companyId,start,end))return BadRequest();
  return Ok(await mediator.Send(new GetEngagementSignalsQuery(tenantId,companyId,start,end),ct));
 }
 /// <summary>Open needs of other members in the member's industries, and how many open needs the member has.</summary>
 [HttpGet("member-opportunities/{companyId:guid}")]
 public async Task<IActionResult> MemberOpportunities(Guid companyId,Guid tenantId,CancellationToken ct){
  if(!Scope(tenantId))return Forbid("InsightsRead");
  if(tenantId==Guid.Empty||companyId==Guid.Empty)return BadRequest();
  return Ok(await mediator.Send(new GetMemberTradeOpportunitiesQuery(tenantId,companyId),ct));
 }
 // Any policy window up to a year, in UTC, ending no later than now.
 private static bool SignalWindow(Guid tenant,Guid company,DateTimeOffset start,DateTimeOffset end)=>tenant!=Guid.Empty&&company!=Guid.Empty&&start.Offset==TimeSpan.Zero&&end.Offset==TimeSpan.Zero&&start<end&&end-start<=TimeSpan.FromDays(366)&&end<=DateTimeOffset.UtcNow.AddMinutes(1);
}
