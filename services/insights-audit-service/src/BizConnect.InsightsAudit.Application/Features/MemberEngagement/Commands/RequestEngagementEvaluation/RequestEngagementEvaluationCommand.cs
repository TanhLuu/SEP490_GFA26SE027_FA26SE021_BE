using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RequestEngagementEvaluation;

/// <summary>An association administrator's "evaluate again", instead of waiting for the daily run.</summary>
public sealed record RequestEngagementEvaluationCommand(Guid TenantId) : ICommand<EngagementEvaluationResult>;
