using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using MediatR;
namespace BizConnect.InsightsAudit.Application;
public sealed class ReportingService(ICurrentActor actor, IReportingStore store,
    IAuditRefresh? auditRefresh = null, BizConnect.Caching.IReadCache? cache = null, IEngagementTenantMembers? members = null) :
    IRequestHandler<SearchAudit,PageResult<AuditEvent>>, IRequestHandler<GetReport,ReportResult>,
    IRequestHandler<GetRisks,EngagementDashboardPage>, IRequestHandler<QueueExport,ExportStatus>,
    IRequestHandler<GetExport,ExportStatus>, IRequestHandler<DownloadExport,ExportDownload>
{
    public Guid Authorize(Guid? tenant,string permission) => RequireAuthorization(actor, tenant, permission);

    public static Guid RequireAuthorization(ICurrentActor actor, Guid? tenant, string permission)
    {
        ReportingRules.Require(actor.AccountId is not null,"UNAUTHORIZED",401);
        ReportingRules.Require(actor.Role is "SUPER_ADMIN" or "ASSOCIATION_ADMIN" or "CUSTOM","FORBIDDEN",403);
        ReportingRules.Require(actor.Role == "SUPER_ADMIN" || tenant is not null && tenant != Guid.Empty && actor.TenantId == tenant,"FORBIDDEN",403);
        ReportingRules.Require(actor.Permissions.Contains(permission),"FORBIDDEN",403);
        return actor.AccountId!.Value;
    }
    public static Guid RequireMemberSupportAuthorization(ICurrentActor actor, Guid tenant)
    {
        var account = RequireAuthorization(actor, tenant, "INSIGHTS_REPORT_READ");
        ReportingRules.Require(actor.Role is "ASSOCIATION_ADMIN" or "CUSTOM", "FORBIDDEN", 403);
        return account;
    }
    public async Task<PageResult<AuditEvent>> Handle(SearchAudit request,CancellationToken ct)
    {
        var id=Authorize(request.TenantId,"INSIGHTS_AUDIT_READ"); Validate(request.Filter);
        // Authorization precedes reconciliation: unauthorized requests never invoke an owner service.
        var sync = auditRefresh is not null
            ? await auditRefresh.RefreshAsync(request.TenantId, ct) : null;
        var result=await store.SearchAsync(request.TenantId,request.Filter,ct);
        if(actor.Role=="SUPER_ADMIN" && request.TenantId is not null) await store.PrivilegedAsync(id,request.TenantId,"AUDIT_SEARCH",null,request.Correlation,ct);
        return result with { Synchronization = sync };
    }
    public Task<ReportResult> Handle(GetReport request,CancellationToken ct)
    {
        Authorize(request.TenantId,request.Code=="PAYMENT"?"INSIGHTS_FINANCIAL_READ":"INSIGHTS_REPORT_READ");
        ReportingCatalog.Validate(request.Code,request.Period);
        return cache is null ? store.ReportAsync(request.TenantId,request.Code,request.Period,ct)
            : cache.ReadAsync(request.TenantId.ToString("N"), "reports",
                new { request.TenantId, request.Code, request.Period }, 30,
                token => store.ReportAsync(request.TenantId,request.Code,request.Period,token), ct);
    }
    public async Task<EngagementDashboardPage> Handle(GetRisks request,CancellationToken ct)
    {
        RequireMemberSupportAuthorization(actor,request.TenantId); ReportingRules.Page(request.Page,request.Size);
        var roster=members is null?null:await members.InTenantAsync(request.TenantId,ct);
        return await store.RisksAsync(request.TenantId,request.Page,request.Size,ct,roster);
    }
    public async Task<ExportStatus> Handle(QueueExport request,CancellationToken ct)
    {
        var id=Authorize(request.TenantId,"INSIGHTS_EXPORT"); ReportingRules.Require((request.Report is null)!=(request.Audit is null));
        if(request.Report is not null) {
            // Reports are association-scoped; only audit exports have a platform-wide scope.
            ReportingRules.Require(request.TenantId is not null,"TENANT_SCOPE_REQUIRED");
            Authorize(request.TenantId,request.Report.ReportCode=="PAYMENT"?"INSIGHTS_FINANCIAL_READ":"INSIGHTS_REPORT_READ");
            ReportingCatalog.Validate(request.Report.ReportCode,request.Report.Period);
            ReportingRules.Require(request.Report.Format is "CSV" or "XLSX" or "PDF","FORMAT_NOT_SUPPORTED");
            var report = await store.ReportAsync(request.TenantId!.Value, request.Report.ReportCode, request.Report.Period, ct);
            ReportingRules.Require(report.Current.Count > 0 && report.Availability == "OBSERVED_DATA", "REPORT_DATA_UNAVAILABLE", 409);
        } else { Authorize(request.TenantId,"INSIGHTS_AUDIT_READ"); Validate(request.Audit!); }
        var job=await store.QueueAsync(request.TenantId,id,request.Report,request.Audit,ct,request.Correlation);
        return job;
    }
    public async Task<ExportStatus> Handle(GetExport request,CancellationToken ct)
    {
        var id=Authorize(request.TenantId,"INSIGHTS_EXPORT");
        var job=await store.StatusAsync(request.Id,request.Audit,request.TenantId,id,ct) ?? throw new InsightsFailure(404,"EXPORT_NOT_FOUND");
        if(!request.Audit)ReportingRules.Require(ReportingCatalog.Families.Contains(job.Kind),"REPORT_NOT_SUPPORTED",410);
        return job;
    }
    public async Task<ExportDownload> Handle(DownloadExport request,CancellationToken ct)
    {
        var id=Authorize(request.TenantId,"INSIGHTS_EXPORT");
        // Recheck the current permission for the stored report family, including finance.
        var job=await store.StatusAsync(request.Id,request.Audit,request.TenantId,id,ct) ?? throw new InsightsFailure(404,"EXPORT_NOT_FOUND");
        if(!request.Audit)ReportingRules.Require(ReportingCatalog.Families.Contains(job.Kind),"REPORT_NOT_SUPPORTED",410);
        Authorize(request.TenantId,request.Audit?"INSIGHTS_AUDIT_READ":job.Kind=="PAYMENT"?"INSIGHTS_FINANCIAL_READ":"INSIGHTS_REPORT_READ");
        return await store.DownloadAsync(request.Id,request.Audit,request.TenantId,id,ct);
    }
    public static void Validate(AuditFilter f)
    {
        ReportingRules.Period(f.Start,f.End); ReportingRules.Page(f.Page,f.Size);
        ReportingRules.Require(f.Category is null || (Enum.TryParse<AuditCategory>(f.Category, out var category) && Enum.IsDefined(category) && category.ToString() == f.Category));
        ReportingRules.Require(f.Result is null or "SUCCESS" or "FAILURE" or "DENIED");
        ReportingRules.Require(new[]{f.Action,f.ResourceType}.All(x=>x is null || x.Length is >0 and <=200));
        ReportingRules.Require(f.Search is null || f.Search.Length <= 200);
    }
}
