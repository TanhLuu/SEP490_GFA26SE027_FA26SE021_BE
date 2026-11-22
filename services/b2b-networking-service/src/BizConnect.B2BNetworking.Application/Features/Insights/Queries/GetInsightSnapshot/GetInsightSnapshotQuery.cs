using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetInsightSnapshot;

/// <summary>Service-to-service read for Insights; no signed-in actor.</summary>
public sealed record GetInsightSnapshotQuery(Guid? Tenant, DateTimeOffset Start, DateTimeOffset End) : IQuery<IReadOnlyList<InsightMetric>>, ISystemRequest;
