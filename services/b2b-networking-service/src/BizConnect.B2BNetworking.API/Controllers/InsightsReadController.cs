using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetEngagementSignals;
using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetInsightSnapshot;
using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetInsightEvidence;
using BizConnect.B2BNetworking.Application.Features.Insights;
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
 // Any policy window up to a year, in UTC, ending no later than now.
 private static bool SignalWindow(Guid tenant,Guid company,DateTimeOffset start,DateTimeOffset end)=>tenant!=Guid.Empty&&company!=Guid.Empty&&start.Offset==TimeSpan.Zero&&end.Offset==TimeSpan.Zero&&start<end&&end-start<=TimeSpan.FromDays(366)&&end<=DateTimeOffset.UtcNow.AddMinutes(1);
 [HttpGet("snapshot")]
 public async Task<IActionResult> Snapshot(Guid? tenantId,DateTimeOffset start,DateTimeOffset end,CancellationToken ct){
  if(!Scope(tenantId))return Forbid("InsightsRead");
  if(tenantId is null||tenantId==Guid.Empty||start.Offset!=TimeSpan.Zero||end.Offset!=TimeSpan.Zero||!BizConnect.Time.VietnamTime.IsDayStart(start)||end-start!=TimeSpan.FromDays(1)||start>DateTimeOffset.UtcNow)return BadRequest();
  return Ok(await mediator.Send(new GetInsightSnapshotQuery(tenantId,start,end),ct));
 }
 [HttpGet("evidence")]
 public async Task<IActionResult> Evidence(Guid? tenantId,string channel,CancellationToken ct,Guid? after=null,int size=100){
  if(!Scope(tenantId))return Forbid("InsightsRead");
  if(tenantId is null||tenantId==Guid.Empty||after==Guid.Empty||size is <1 or >100||!new[]{"connection-history","meeting-history"}.Contains(channel,StringComparer.Ordinal))return BadRequest();
  return Ok(await mediator.Send(new GetInsightEvidenceQuery(tenantId,channel,after,size),ct));
 }
}
