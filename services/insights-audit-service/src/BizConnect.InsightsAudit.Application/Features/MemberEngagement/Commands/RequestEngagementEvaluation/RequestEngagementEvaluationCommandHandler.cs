using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RequestEngagementEvaluation;

public sealed class RequestEngagementEvaluationCommandHandler(ICurrentActor actor, IEngagementFlagStore flags, ISender sender, TimeProvider clock,
    IEngagementTenantSettingsStore? settings = null)
    : IRequestHandler<RequestEngagementEvaluationCommand, EngagementEvaluationResult>
{
    public async Task<EngagementEvaluationResult> Handle(RequestEngagementEvaluationCommand request, CancellationToken ct)
    {
        InsightsAuthorization.RequireMemberSupport(actor, request.TenantId);
        var changedAt = settings is null ? null : (await settings.FindAsync(request.TenantId, ct))?.UpdatedAt;
        EngagementFlagRules.EnsureCanRerun((await flags.LastEvaluationAsync(request.TenantId, ct))?.EvaluatedAt, clock.GetUtcNow(), changedAt);
        return await sender.Send(new EvaluateEngagementFlagsCommand(request.TenantId), ct);
    }
}
