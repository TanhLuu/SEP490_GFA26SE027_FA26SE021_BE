using BizConnect.InsightsAudit.Domain;
using MediatR;

namespace BizConnect.InsightsAudit.Application;

public interface IInsightsPackagePolicy { Task RequireAsync(Guid tenant, string code, CancellationToken ct); }
public sealed class InsightsPackageBehavior<TRequest, TResponse>(ICurrentActor actor, IInsightsPackagePolicy policy)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var tenant = request switch
        {
            GetReport r => r.TenantId, GetRisks r => r.TenantId, AnalyzeEngagement r => r.TenantId, QueueEngagementNarrative r => r.TenantId, GetEngagementNarrativeJob r => r.TenantId,
            QueueExport r => r.TenantId, GetExport r => r.TenantId, DownloadExport r => r.TenantId,
            _ => null
        };
        // Platform-wide SuperAdmin reporting has no association subscription.
        if (tenant is null) return await next();
        ReportingService.RequireAuthorization(actor, tenant, request is AnalyzeEngagement or GetRisks ? "INSIGHTS_REPORT_READ"
            : request is QueueExport or GetExport or DownloadExport ? "INSIGHTS_EXPORT"
            : request is GetReport report && report.Code == "PAYMENT" ? "INSIGHTS_FINANCIAL_READ" : "INSIGHTS_REPORT_READ");
        if (request is GetReport { Code: "ENGAGEMENT" } or GetRisks or AnalyzeEngagement || request is QueueExport { Report.ReportCode: "ENGAGEMENT" })
            await policy.RequireAsync(tenant.Value, "ADVANCED_ANALYTICS", ct);
        // AI jobs queue and status use local authorization only; the durable worker rechecks both package groups.
        if (request is QueueExport or GetExport or DownloadExport)
            await policy.RequireAsync(tenant.Value, "REPORT_EXPORT", ct);
        return await next();
    }
}
