using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetEngagementSignals;

/// <summary>Service-to-service read for Insights; no signed-in actor.</summary>
public sealed record GetEngagementSignalsQuery(Guid Tenant, Guid Company, DateTimeOffset Start, DateTimeOffset End) : IQuery<EngagementSignals>, ISystemRequest;
