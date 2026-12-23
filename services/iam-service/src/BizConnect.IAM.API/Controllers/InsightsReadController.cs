using BizConnect.IAM.Application.Features.Insights.Queries.GetEngagementSignals;
using BizConnect.IAM.Application.Features.Insights.Queries.GetTenantAdministrators;
using BizConnect.IAM.Application.Features.Insights.Queries.GetAuditActorNames;
using BizConnect.Insights;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.IAM.API.Controllers;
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
 [HttpGet("tenant-administrators")]
 public async Task<IActionResult> TenantAdministrators(Guid tenantId,CancellationToken ct){
  if(!Scope(tenantId))return Forbid("InsightsRead");
  if(tenantId==Guid.Empty)return BadRequest();
  return Ok(await mediator.Send(new GetTenantAdministratorsQuery(tenantId),ct));
 }
 /// <summary>Names of the accounts behind audit events; at most 50 ids per call. Without tenantId the caller needs the platform
 /// scope (Super Admin's log), and platform administrators are named too.</summary>
 [HttpGet("audit-actors")]
 public async Task<IActionResult> AuditActors(Guid? tenantId,[FromQuery] Guid[] ids,CancellationToken ct){
  if(!Scope(tenantId))return Forbid("InsightsRead");
  if(tenantId==Guid.Empty||ids.Length>GetAuditActorNamesQueryHandler.MaximumAccounts)return BadRequest();
  return Ok(await mediator.Send(new GetAuditActorNamesQuery(tenantId,ids),ct));
 }
 // Any policy window up to a year, in UTC, ending no later than now.
 private static bool SignalWindow(Guid tenant,Guid company,DateTimeOffset start,DateTimeOffset end)=>InsightEvidenceRequests.IsValidSignalWindow(tenant,company,start,end);
}
