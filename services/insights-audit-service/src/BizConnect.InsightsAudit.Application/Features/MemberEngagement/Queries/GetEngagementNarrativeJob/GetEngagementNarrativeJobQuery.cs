using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementNarrativeJob;

public sealed record GetEngagementNarrativeJobQuery(Guid TenantId, Guid JobId) : IQuery<EngagementNarrativeJobView>;
