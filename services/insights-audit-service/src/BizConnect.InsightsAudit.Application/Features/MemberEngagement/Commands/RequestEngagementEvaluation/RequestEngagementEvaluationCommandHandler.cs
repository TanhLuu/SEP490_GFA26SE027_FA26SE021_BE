using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RequestEngagementEvaluation;

public sealed class RequestEngagementEvaluationCommandHandler(ICurrentActor actor, IEngagementFlagStore flags, ISender sender, TimeProvider clock)
    : IRequestHandler<RequestEngagementEvaluationCommand, EngagementEvaluationResult>
{
    public async Task<EngagementEvaluationResult> Handle(RequestEngagementEvaluationCommand request, CancellationToken ct)
    {
        InsightsAuthorization.RequireMemberSupport(actor, request.TenantId);
        EngagementFlagRules.EnsureCanRerun((await flags.LastEvaluationAsync(request.TenantId, ct))?.EvaluatedAt, clock.GetUtcNow());
        return await sender.Send(new EvaluateEngagementFlagsCommand(request.TenantId), ct);
    }
}
