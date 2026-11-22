using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Insights.Queries.GetEngagementSignals;

public sealed record GetEngagementSignalsQuery(Guid Tenant, Guid Company, DateTimeOffset Start, DateTimeOffset End) : IQuery<EngagementSignals>;
