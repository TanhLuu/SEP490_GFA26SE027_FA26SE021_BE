using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementTrainingData;

/// <summary>Super Admin: anonymised, labelled observations of the associations that agreed to share.</summary>
public sealed record GetEngagementTrainingDataQuery : IQuery<EngagementTrainingDataView>;
