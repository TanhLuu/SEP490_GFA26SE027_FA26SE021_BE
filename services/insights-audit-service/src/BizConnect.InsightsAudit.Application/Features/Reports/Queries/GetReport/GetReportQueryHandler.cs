using BizConnect.Caching;
using BizConnect.InsightsAudit.Application.Common;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Reports.Queries.GetReport;

public sealed class GetReportQueryHandler(ICurrentActor actor, IReportStore store, IReadCache? cache = null)
    : IRequestHandler<GetReportQuery, ReportResult>
{
    public Task<ReportResult> Handle(GetReportQuery request, CancellationToken ct)
    {
        InsightsAuthorization.Require(actor, request.TenantId, InsightsAuthorization.ReportPermission(request.Code));
        ReportingCatalog.Validate(request.Code, request.Period);
        return cache is null ? store.ReportAsync(request.TenantId, request.Code, request.Period, ct)
            : cache.ReadAsync(request.TenantId.ToString("N"), "reports",
                new { request.TenantId, request.Code, request.Period }, 30,
                token => store.ReportAsync(request.TenantId, request.Code, request.Period, token), ct);
    }
}
