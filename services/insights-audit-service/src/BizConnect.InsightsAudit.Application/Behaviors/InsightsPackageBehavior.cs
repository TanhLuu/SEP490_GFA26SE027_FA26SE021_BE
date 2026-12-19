using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Exports.Commands.QueueExport;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.DownloadExport;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExport;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.QueueEngagementNarrative;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RefreshEngagementFlags;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RefreshMemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RequestEngagementEvaluation;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSettings;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSettings;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementNarrativeJob;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;
using BizConnect.InsightsAudit.Application.Features.Reports.Queries.GetReport;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Behaviors;

/// <summary>Checks the role, then the association's package capability, before an association-scoped request runs.</summary>
public sealed class InsightsPackageBehavior<TRequest, TResponse>(ICurrentActor actor, IInsightsPackagePolicy policy)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var tenant = request switch
        {
            GetReportQuery r => r.TenantId, GetEngagementRisksQuery r => r.TenantId,
            QueueEngagementNarrativeCommand r => r.TenantId, GetEngagementNarrativeJobQuery r => r.TenantId,
            RequestEngagementEvaluationCommand r => r.TenantId, RefreshEngagementFlagsCommand r => r.TenantId,
            RefreshMemberEngagementCommand r => r.TenantId,
            GetEngagementSettingsQuery r => r.TenantId, UpdateEngagementSettingsCommand r => r.TenantId,
            QueueExportCommand r => r.TenantId, GetExportQuery r => r.TenantId, DownloadExportQuery r => r.TenantId,
            _ => null
        };
        // Platform-wide SuperAdmin reporting has no association subscription.
        if (tenant is null) return await next();
        if (request is GetEngagementRisksQuery or QueueEngagementNarrativeCommand or GetEngagementNarrativeJobQuery or RequestEngagementEvaluationCommand
            or RefreshEngagementFlagsCommand or RefreshMemberEngagementCommand or GetEngagementSettingsQuery or UpdateEngagementSettingsCommand)
            InsightsAuthorization.RequireMemberSupport(actor, tenant.Value);
        else
            InsightsAuthorization.Require(actor, tenant, request is QueueExportCommand or GetExportQuery or DownloadExportQuery ? "INSIGHTS_EXPORT"
                : request is GetReportQuery report ? InsightsAuthorization.ReportPermission(report.Code) : "INSIGHTS_REPORT_READ");
        if (request is GetEngagementRisksQuery or RequestEngagementEvaluationCommand or RefreshEngagementFlagsCommand or RefreshMemberEngagementCommand
            or GetEngagementSettingsQuery or UpdateEngagementSettingsCommand)
            await policy.RequireAsync(tenant.Value, "ADVANCED_ANALYTICS", ct);
        // AI jobs queue and status use local authorization only; the durable worker rechecks both package groups.
        if (request is QueueExportCommand or GetExportQuery or DownloadExportQuery)
            await policy.RequireAsync(tenant.Value, "REPORT_EXPORT", ct);
        return await next();
    }
}
