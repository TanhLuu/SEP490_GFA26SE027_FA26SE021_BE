using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSchedule;

public sealed record UpdateEngagementScheduleCommand(EngagementScheduleChange Change) : ICommand<EngagementScheduleView>;
