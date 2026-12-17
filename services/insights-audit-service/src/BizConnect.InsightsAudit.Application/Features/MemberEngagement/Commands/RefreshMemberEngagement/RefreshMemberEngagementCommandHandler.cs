using BizConnect.InsightsAudit.Application.Common;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RefreshMemberEngagement;

public sealed class RefreshMemberEngagementCommandHandler(ICurrentActor actor, EngagementMemberRefresh refresh)
    : IRequestHandler<RefreshMemberEngagementCommand, EngagementRefreshResult>
{
    public Task<EngagementRefreshResult> Handle(RefreshMemberEngagementCommand request, CancellationToken ct)
    {
        InsightsAuthorization.RequireMemberSupport(actor, request.TenantId);
        return refresh.RefreshAsync(request.TenantId, request.CompanyId, ct);
    }
}
