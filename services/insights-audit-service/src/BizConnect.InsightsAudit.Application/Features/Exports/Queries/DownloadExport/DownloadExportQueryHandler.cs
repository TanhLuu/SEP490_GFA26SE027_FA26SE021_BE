using BizConnect.InsightsAudit.Application.Common;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Queries.DownloadExport;

public sealed class DownloadExportQueryHandler(ICurrentActor actor, IExportStore exports) : IRequestHandler<DownloadExportQuery, ExportDownload>
{
    public async Task<ExportDownload> Handle(DownloadExportQuery request, CancellationToken ct)
    {
        var id = InsightsAuthorization.Require(actor, request.TenantId, "INSIGHTS_EXPORT");
        // Rechecked at download: a permission removed after the export was queued blocks the file.
        InsightsAuthorization.Require(actor, request.TenantId, "INSIGHTS_AUDIT_READ");
        return await exports.DownloadAsync(request.Id, request.TenantId, id, ct);
    }
}
