using BizConnect.CommunityEvent.Application.Features.Insights;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadInsightSnapshot;
public sealed record ReadInsightSnapshotQuery(Guid? Tenant, DateTimeOffset Start, DateTimeOffset End) : IRequest<IReadOnlyList<InsightMetric>>;
