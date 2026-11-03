using MediatR;

using BizConnect.CompanyMembership.Application.Features.Insights;
namespace BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadInsightSnapshot;
public sealed record ReadInsightSnapshotQuery(Guid? Tenant, DateTimeOffset Start, DateTimeOffset End) : IRequest<IReadOnlyList<InsightMetric>>;
