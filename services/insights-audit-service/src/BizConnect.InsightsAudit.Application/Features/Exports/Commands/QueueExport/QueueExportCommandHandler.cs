using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Commands.QueueExport;

public sealed class QueueExportCommandHandler(ICurrentActor actor, IExportStore exports, IReportStore reports, ExportOptions? options = null)
    : IRequestHandler<QueueExportCommand, ExportStatus>
{
    public async Task<ExportStatus> Handle(QueueExportCommand request, CancellationToken ct)
    {
        var id = InsightsAuthorization.Require(actor, request.TenantId, "INSIGHTS_EXPORT");
        ReportingRules.Require((request.Report is null) != (request.Audit is null));
        if (request.Report is not null)
        {
            // Reports are association-scoped; only audit exports have a platform-wide scope.
            ReportingRules.Require(request.TenantId is not null, "TENANT_SCOPE_REQUIRED");
            InsightsAuthorization.Require(actor, request.TenantId, InsightsAuthorization.ReportPermission(request.Report.ReportCode));
            ReportingCatalog.Validate(request.Report.ReportCode, request.Report.Period);
            ReportingRules.Require(request.Report.Format is "CSV" or "XLSX" or "PDF", "FORMAT_NOT_SUPPORTED");
            var report = await reports.ReportAsync(request.TenantId!.Value, request.Report.ReportCode, request.Report.Period, ct);
            ReportingRules.Require(report.Current.Count > 0 && report.Availability == "OBSERVED_DATA", "REPORT_DATA_UNAVAILABLE", InsightsFailureKind.Conflict);
        }
        else { InsightsAuthorization.Require(actor, request.TenantId, "INSIGHTS_AUDIT_READ"); AuditRules.Validate(request.Audit!); }
        return await exports.QueueAsync(request.TenantId, id, request.Report, request.Audit, ct, request.Correlation, (options ?? new()).MaxOutstandingPerAccount);
    }
}
