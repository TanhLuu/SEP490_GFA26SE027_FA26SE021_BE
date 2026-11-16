using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Queries.DownloadExport;

public sealed class DownloadExportQueryHandler(ICurrentActor actor, IExportStore exports) : IRequestHandler<DownloadExportQuery, ExportDownload>
{
    public async Task<ExportDownload> Handle(DownloadExportQuery request, CancellationToken ct)
    {
        var id = InsightsAuthorization.Require(actor, request.TenantId, "INSIGHTS_EXPORT");
        // Recheck the current permission for the stored report family, including finance.
        var job = await exports.StatusAsync(request.Id, request.Audit, request.TenantId, id, ct) ?? throw new InsightsFailure(InsightsFailureKind.NotFound, "EXPORT_NOT_FOUND");
        if (!request.Audit) ReportingRules.Require(ReportingCatalog.Families.Contains(job.Kind), "REPORT_NOT_SUPPORTED", InsightsFailureKind.Gone);
        InsightsAuthorization.Require(actor, request.TenantId, request.Audit ? "INSIGHTS_AUDIT_READ" : InsightsAuthorization.ReportPermission(job.Kind));
        return await exports.DownloadAsync(request.Id, request.Audit, request.TenantId, id, ct);
    }
}
