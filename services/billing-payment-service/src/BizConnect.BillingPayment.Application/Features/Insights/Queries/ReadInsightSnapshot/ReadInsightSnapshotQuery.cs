using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Insights.Queries.ReadInsightSnapshot;
public sealed record ReadInsightSnapshotQuery(Guid? Tenant, DateTimeOffset Start, DateTimeOffset End) : IRequest<IReadOnlyList<InsightMetric>>;
