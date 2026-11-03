using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetInsightSnapshot;

public sealed class GetInsightSnapshotQueryHandler(IInsightsReader reader) : IRequestHandler<GetInsightSnapshotQuery, IReadOnlyList<InsightMetric>>
{
    public Task<IReadOnlyList<InsightMetric>> Handle(GetInsightSnapshotQuery r, CancellationToken ct) => reader.SnapshotAsync(r.Tenant, r.Start, r.End, ct);
}
