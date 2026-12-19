using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RefreshEngagementFlags;

public sealed class RefreshEngagementFlagsCommandHandler(ICurrentActor actor, IEngagementFlagStore flags, ISender sender, TimeProvider clock,
    EngagementRefreshGate gate) : IRequestHandler<RefreshEngagementFlagsCommand, EngagementRefreshResult>
{
    public async Task<EngagementRefreshResult> Handle(RefreshEngagementFlagsCommand request, CancellationToken ct)
    {
        var tenant = request.TenantId;
        InsightsAuthorization.RequireMemberSupport(actor, tenant);
        var last = (await flags.LastEvaluationAsync(tenant, ct))?.EvaluatedAt;
        if (!EngagementFlagRules.DataRefreshDue(last, clock.GetUtcNow()) || !gate.TryStart(tenant))
            return new(false, last);
        try
        {
            var result = await sender.Send(new EvaluateEngagementFlagsCommand(tenant), ct);
            return new(true, result.EvaluatedAt, result);
        }
        finally
        {
            gate.Finish(tenant);
        }
    }
}
