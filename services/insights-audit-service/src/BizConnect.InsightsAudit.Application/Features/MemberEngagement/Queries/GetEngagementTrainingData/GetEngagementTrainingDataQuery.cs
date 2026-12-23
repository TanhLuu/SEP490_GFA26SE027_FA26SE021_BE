using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementTrainingData;

/// <summary>Super Admin: anonymised, labelled observations of the associations that agreed to share. CountsOnly leaves out the rows.</summary>
public sealed record GetEngagementTrainingDataQuery(bool CountsOnly = false) : IQuery<EngagementTrainingDataView>;
