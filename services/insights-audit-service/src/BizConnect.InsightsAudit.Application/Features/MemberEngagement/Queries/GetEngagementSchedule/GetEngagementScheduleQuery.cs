using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSchedule;

public sealed record GetEngagementScheduleQuery : IQuery<EngagementScheduleView>;
