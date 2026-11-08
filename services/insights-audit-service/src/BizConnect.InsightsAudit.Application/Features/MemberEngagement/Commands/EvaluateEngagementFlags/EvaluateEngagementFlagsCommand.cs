using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;

/// <summary>Internal (worker or an authorized rerun): classify every current member of the association.</summary>
public sealed record EvaluateEngagementFlagsCommand(Guid TenantId) : ICommand<EngagementEvaluationResult>;
