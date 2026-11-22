using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExport;

public sealed class GetExportQueryHandler(ICurrentActor actor, IExportStore exports) : IRequestHandler<GetExportQuery, ExportStatus>
{
    public async Task<ExportStatus> Handle(GetExportQuery request, CancellationToken ct)
    {
        var id = InsightsAuthorization.Require(actor, request.TenantId, "INSIGHTS_EXPORT");
        var job = await exports.StatusAsync(request.Id, request.Audit, request.TenantId, id, ct) ?? throw new InsightsFailure(InsightsFailureKind.NotFound, "EXPORT_NOT_FOUND");
        if (!request.Audit) ReportingRules.Require(ReportingCatalog.Families.Contains(job.Kind), "REPORT_NOT_SUPPORTED", InsightsFailureKind.Gone);
        return job;
    }
}
