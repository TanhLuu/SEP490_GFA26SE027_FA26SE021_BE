using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.QueueEngagementNarrative;

/// <summary>ClientRequestId makes a repeated request return the same job.</summary>
public sealed record QueueEngagementNarrativeCommand(Guid TenantId, Guid CompanyId, Guid ClientRequestId) : ICommand<EngagementNarrativeJobView>;
