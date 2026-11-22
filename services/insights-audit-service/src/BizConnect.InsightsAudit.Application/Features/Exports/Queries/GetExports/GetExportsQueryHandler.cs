using BizConnect.InsightsAudit.Application.Common;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExports;

public sealed class GetExportsQueryHandler(ICurrentActor actor, IExportStore exports) : IRequestHandler<GetExportsQuery, IReadOnlyList<ExportStatus>>
{
    public const int Limit = 50;

    public Task<IReadOnlyList<ExportStatus>> Handle(GetExportsQuery request, CancellationToken ct)
    {
        var id = InsightsAuthorization.Require(actor, request.TenantId, "INSIGHTS_EXPORT");
        return exports.ListAsync(request.TenantId, id, Limit, ct);
    }
}
