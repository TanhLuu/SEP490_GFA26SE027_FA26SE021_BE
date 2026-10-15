using BizConnect.InsightsAudit.Application;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.InsightsAudit.API.Controllers;
[ApiController,Authorize]
[Route("api/insights/tenants/{tenantId:guid}")]
[Route("api/admin/insights")]
public sealed class ReportingController(ISender mediator) : ControllerBase
{
    private Guid? Correlation=>Guid.TryParse(HttpContext.TraceIdentifier,out var id)?id:null;
    [HttpGet("audit")]
    public Task<PageResult<BizConnect.InsightsAudit.Domain.Entities.AuditEvent>> Audit([FromQuery]AuditFilter filter,CancellationToken ct,[FromRoute]Guid? tenantId=null)=>mediator.Send(new SearchAudit(tenantId,filter,Correlation),ct);
    [HttpGet("reports/{code}")]
    public Task<ReportResult> Report(string code,[FromQuery]PeriodFilter period,CancellationToken ct,[FromRoute]Guid? tenantId=null)=>mediator.Send(new GetReport(tenantId,code,period),ct);
    [HttpPost("report-exports")]
    public async Task<ActionResult<ExportStatus>> Export(ExportInput input,CancellationToken ct,[FromRoute]Guid? tenantId=null)
    {var result=await mediator.Send(new QueueExport(tenantId,input,null,Correlation),ct);return Accepted(result);}
    [HttpPost("audit-exports")]
    public async Task<ActionResult<ExportStatus>> AuditExport(AuditFilter input,CancellationToken ct,[FromRoute]Guid? tenantId=null)
    {var result=await mediator.Send(new QueueExport(tenantId,null,input,Correlation),ct);return Accepted(result);}
    [HttpGet("report-exports/{id:guid}")]
    public Task<ExportStatus> Status(Guid id,CancellationToken ct,[FromRoute]Guid? tenantId=null)=>mediator.Send(new GetExport(tenantId,id,false),ct);
    [HttpGet("audit-exports/{id:guid}")]
    public Task<ExportStatus> AuditStatus(Guid id,CancellationToken ct,[FromRoute]Guid? tenantId=null)=>mediator.Send(new GetExport(tenantId,id,true),ct);
    [HttpGet("report-exports/{id:guid}/download")]
    public Task<IActionResult> Download(Guid id,CancellationToken ct,[FromRoute]Guid? tenantId=null)=>FileAsync(id,false,tenantId,ct);
    [HttpGet("audit-exports/{id:guid}/download")]
    public Task<IActionResult> AuditDownload(Guid id,CancellationToken ct,[FromRoute]Guid? tenantId=null)=>FileAsync(id,true,tenantId,ct);
    private async Task<IActionResult> FileAsync(Guid id,bool audit,Guid? tenant,CancellationToken ct)
    {var file=await mediator.Send(new DownloadExport(tenant,id,audit),ct);Response.Headers["X-Checksum-Sha256"]=file.Checksum;return File(file.Bytes,file.ContentType,file.FileName);}
}
[ApiController,Authorize,Route("api/insights/tenants/{tenantId:guid}/engagement")]
public sealed class EngagementController(ISender mediator) : ControllerBase
{
    public sealed record NarrativeInput(Guid ClientRequestId);
    [HttpPost("{companyId:guid}/ai-analysis")]
    public async Task<ActionResult<EngagementNarrativeJobView>> Narrative(Guid tenantId, Guid companyId, NarrativeInput input, CancellationToken ct)
    {
        var job = await mediator.Send(new QueueEngagementNarrative(tenantId, companyId, input.ClientRequestId), ct);
        if (job.Status is "SUCCEEDED" or "FAILED") return Ok(job);
        Response.Headers.RetryAfter = job.RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return AcceptedAtAction(nameof(NarrativeStatus), new { tenantId, jobId = job.JobId }, job);
    }
    [HttpGet("ai-analysis/jobs/{jobId:guid}")]
    public Task<EngagementNarrativeJobView> NarrativeStatus(Guid tenantId, Guid jobId, CancellationToken ct) =>
        mediator.Send(new GetEngagementNarrativeJob(tenantId, jobId), ct);
    [HttpPost("{companyId:guid}/analyze")]
    public async Task<IActionResult> Analyze(Guid tenantId,Guid companyId,CancellationToken ct){
        var correlation=Guid.TryParse(HttpContext.TraceIdentifier,out var parsed)?parsed:Guid.NewGuid();
        return Ok(new{status=await mediator.Send(new AnalyzeEngagement(tenantId,companyId,correlation),ct)});
    }
    [HttpGet]
    public Task<PageResult<BizConnect.InsightsAudit.Domain.Entities.EngagementRiskProjection>> List(Guid tenantId,CancellationToken ct,int page=1,int size=50,string? riskLevel=null)=>mediator.Send(new GetRisks(tenantId,page,size,riskLevel),ct);
}
