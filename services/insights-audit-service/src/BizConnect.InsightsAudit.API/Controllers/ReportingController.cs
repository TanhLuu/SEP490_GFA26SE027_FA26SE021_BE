using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Application.Features.Audit.Queries.SearchAudit;
using BizConnect.InsightsAudit.Application.Features.Exports.Commands.QueueExport;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.DownloadExport;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExport;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExports;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.QueueEngagementNarrative;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RefreshEngagementFlags;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RefreshMemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RequestEngagementEvaluation;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSchedule;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSchedule;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSettings;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementTrainingData;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSettings;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementNarrativeJob;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetMemberCareActions;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;
using BizConnect.InsightsAudit.Application.Features.Reports.Queries.GetReport;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.InsightsAudit.API.Controllers;
/// <summary>Association reports, audit and exports.</summary>
[ApiController,Authorize]
[Route("api/insights/tenants/{tenantId:guid}")]
public sealed class ReportingController(ISender mediator) : ControllerBase
{
    private Guid? Correlation=>Guid.TryParse(HttpContext.TraceIdentifier,out var id)?id:null;
    [HttpGet("audit")]
    public Task<PageResult<BizConnect.InsightsAudit.Domain.Entities.AuditEvent>> Audit(Guid tenantId,[FromQuery]AuditFilter filter,CancellationToken ct)=>mediator.Send(new SearchAuditQuery(tenantId,filter,Correlation),ct);
    [HttpGet("audit/actors")]
    public Task<IReadOnlyList<AuditActorLabel>> AuditActors(Guid tenantId,[FromQuery] Guid[] ids,CancellationToken ct)=>mediator.Send(new BizConnect.InsightsAudit.Application.Features.Audit.Queries.GetAuditActors.GetAuditActorsQuery(tenantId,ids),ct);
    [HttpGet("reports/{code}")]
    public Task<ReportResult> Report(Guid tenantId,string code,[FromQuery]PeriodFilter period,CancellationToken ct)=>mediator.Send(new GetReportQuery(tenantId,code,period),ct);
    [HttpPost("report-exports")]
    public async Task<ActionResult<ExportStatus>> Export(Guid tenantId,ExportInput input,CancellationToken ct)
    {var result=await mediator.Send(new QueueExportCommand(tenantId,input,null,Correlation),ct);return Accepted(result);}
    [HttpPost("audit-exports")]
    public async Task<ActionResult<ExportStatus>> AuditExport(Guid tenantId,AuditFilter input,CancellationToken ct)
    {var result=await mediator.Send(new QueueExportCommand(tenantId,null,input,Correlation),ct);return Accepted(result);}
    [HttpGet("exports")]
    public Task<IReadOnlyList<ExportStatus>> Exports(Guid tenantId,CancellationToken ct)=>mediator.Send(new GetExportsQuery(tenantId),ct);
    [HttpGet("report-exports/{id:guid}")]
    public Task<ExportStatus> Status(Guid tenantId,Guid id,CancellationToken ct)=>mediator.Send(new GetExportQuery(tenantId,id,false),ct);
    [HttpGet("audit-exports/{id:guid}")]
    public Task<ExportStatus> AuditStatus(Guid tenantId,Guid id,CancellationToken ct)=>mediator.Send(new GetExportQuery(tenantId,id,true),ct);
    [HttpGet("report-exports/{id:guid}/download")]
    public Task<IActionResult> Download(Guid tenantId,Guid id,CancellationToken ct)=>this.ExportFileAsync(mediator,tenantId,id,false,ct);
    [HttpGet("audit-exports/{id:guid}/download")]
    public Task<IActionResult> AuditDownload(Guid tenantId,Guid id,CancellationToken ct)=>this.ExportFileAsync(mediator,tenantId,id,true,ct);
}

/// <summary>Super Admin: when the member classification runs for every association.</summary>
[ApiController,Authorize]
[Route("api/admin/insights/engagement-schedule")]
public sealed class AdminEngagementScheduleController(ISender mediator) : ControllerBase
{
    [HttpGet]
    public Task<EngagementScheduleView> Get(CancellationToken ct)=>mediator.Send(new GetEngagementScheduleQuery(),ct);
    [HttpPut]
    public Task<EngagementScheduleView> Update(EngagementScheduleChange change,CancellationToken ct)=>mediator.Send(new UpdateEngagementScheduleCommand(change),ct);
}

/// <summary>Super Admin: anonymised outcomes of the associations that agreed to share, to train the shared model.</summary>
[ApiController,Authorize]
[Route("api/admin/insights/engagement-training-data")]
public sealed class AdminEngagementTrainingController(ISender mediator) : ControllerBase
{
    [HttpGet]
    public Task<EngagementTrainingDataView> Get(CancellationToken ct)=>mediator.Send(new GetEngagementTrainingDataQuery(),ct);
}

/// <summary>Platform-wide audit for Super Admin: search and audit exports only (reports are association-scoped).</summary>
[ApiController,Authorize]
[Route("api/admin/insights")]
public sealed class AdminAuditController(ISender mediator) : ControllerBase
{
    private Guid? Correlation=>Guid.TryParse(HttpContext.TraceIdentifier,out var id)?id:null;
    [HttpGet("audit")]
    public Task<PageResult<BizConnect.InsightsAudit.Domain.Entities.AuditEvent>> Audit([FromQuery]AuditFilter filter,CancellationToken ct)=>mediator.Send(new SearchAuditQuery(null,filter,Correlation),ct);
    [HttpPost("audit-exports")]
    public async Task<ActionResult<ExportStatus>> AuditExport(AuditFilter input,CancellationToken ct)
    {var result=await mediator.Send(new QueueExportCommand(null,null,input,Correlation),ct);return Accepted(result);}
    [HttpGet("exports")]
    public Task<IReadOnlyList<ExportStatus>> Exports(CancellationToken ct)=>mediator.Send(new GetExportsQuery(null),ct);
    [HttpGet("audit-exports/{id:guid}")]
    public Task<ExportStatus> AuditStatus(Guid id,CancellationToken ct)=>mediator.Send(new GetExportQuery(null,id,true),ct);
    [HttpGet("audit-exports/{id:guid}/download")]
    public Task<IActionResult> AuditDownload(Guid id,CancellationToken ct)=>this.ExportFileAsync(mediator,null,id,true,ct);
}

internal static class ExportFiles
{
    public static async Task<IActionResult> ExportFileAsync(this ControllerBase controller,ISender mediator,Guid? tenant,Guid id,bool audit,CancellationToken ct)
    {var file=await mediator.Send(new DownloadExportQuery(tenant,id,audit),ct);controller.Response.Headers["X-Checksum-Sha256"]=file.Checksum;return controller.File(file.Bytes,file.ContentType,file.FileName);}
}
[ApiController,Authorize,Route("api/insights/tenants/{tenantId:guid}/engagement")]
public sealed class EngagementController(ISender mediator) : ControllerBase
{
    public sealed record NarrativeInput(Guid ClientRequestId);
    [HttpPost("{companyId:guid}/ai-analysis")]
    public async Task<ActionResult<EngagementNarrativeJobView>> Narrative(Guid tenantId, Guid companyId, NarrativeInput input, CancellationToken ct)
    {
        var job = await mediator.Send(new QueueEngagementNarrativeCommand(tenantId, companyId, input.ClientRequestId), ct);
        if (job.Status is EngagementJobStatus.SUCCEEDED or EngagementJobStatus.FAILED) return Ok(job);
        Response.Headers.RetryAfter = job.RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return AcceptedAtAction(nameof(NarrativeStatus), new { tenantId, jobId = job.JobId }, job);
    }
    [HttpGet("ai-analysis/jobs/{jobId:guid}")]
    public Task<EngagementNarrativeJobView> NarrativeStatus(Guid tenantId, Guid jobId, CancellationToken ct) =>
        mediator.Send(new GetEngagementNarrativeJobQuery(tenantId, jobId), ct);
    [HttpGet]
    public Task<EngagementDashboardPage> List(Guid tenantId,CancellationToken ct,int page=1,int size=50,EngagementClassification? classification=null,string sort=EngagementSort.Name)=>
        mediator.Send(new GetEngagementRisksQuery(tenantId,page,size,new(classification,sort)),ct);
    /// <summary>The association's data sharing consent and alert sensitivity.</summary>
    [HttpGet("settings")]
    public Task<EngagementTenantSettingsView> Settings(Guid tenantId,CancellationToken ct)=>mediator.Send(new GetEngagementSettingsQuery(tenantId),ct);
    [HttpPut("settings")]
    public Task<EngagementTenantSettingsView> UpdateSettings(Guid tenantId,EngagementTenantSettingsChange change,CancellationToken ct)=>
        mediator.Send(new UpdateEngagementSettingsCommand(tenantId,change),ct);
    /// <summary>Classify every member now instead of waiting for the daily run (at most every 10 minutes).</summary>
    [HttpPost("evaluations")]
    public Task<EngagementEvaluationResult> Evaluate(Guid tenantId,CancellationToken ct)=>mediator.Send(new RequestEngagementEvaluationCommand(tenantId),ct);
    /// <summary>"Làm mới dữ liệu": reclassifies every member from current activity, at most every 30 seconds, without AI text.</summary>
    [HttpPost("refresh")]
    public Task<EngagementRefreshResult> Refresh(Guid tenantId,CancellationToken ct)=>mediator.Send(new RefreshEngagementFlagsCommand(tenantId),ct);
    /// <summary>"Làm mới dữ liệu" in a member's detail: refreshes that member only, at most every 30 seconds, without AI text.</summary>
    [HttpPost("{companyId:guid}/refresh")]
    public Task<EngagementRefreshResult> RefreshMember(Guid tenantId,Guid companyId,CancellationToken ct)=>mediator.Send(new RefreshMemberEngagementCommand(tenantId,companyId),ct);
    /// <summary>"Việc nên làm" of one member: fixed rules over open events, surveys, votes, business needs and the term end. No AI.</summary>
    [HttpGet("{companyId:guid}/care-actions")]
    public Task<MemberCareActionsView> CareActions(Guid tenantId,Guid companyId,CancellationToken ct)=>mediator.Send(new GetMemberCareActionsQuery(tenantId,companyId),ct);
}
