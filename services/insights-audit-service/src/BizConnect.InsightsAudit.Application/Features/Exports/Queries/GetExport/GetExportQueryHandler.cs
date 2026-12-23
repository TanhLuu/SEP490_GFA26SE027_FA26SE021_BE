using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExport;

public sealed class GetExportQueryHandler(ICurrentActor actor, IExportStore exports) : IRequestHandler<GetExportQuery, ExportStatus>
{
    public async Task<ExportStatus> Handle(GetExportQuery request, CancellationToken ct)
    {
        var id = InsightsAuthorization.Require(actor, request.TenantId, "INSIGHTS_EXPORT");
        return await exports.StatusAsync(request.Id, request.TenantId, id, ct) ?? throw new InsightsFailure(InsightsFailureKind.NotFound, "EXPORT_NOT_FOUND");
    }
}
