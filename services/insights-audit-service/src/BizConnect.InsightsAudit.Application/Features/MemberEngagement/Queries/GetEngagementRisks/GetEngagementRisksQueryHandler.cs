using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;

public sealed class GetEngagementRisksQueryHandler(ICurrentActor actor, IEngagementRiskStore store, IEngagementTenantMembers members)
    : IRequestHandler<GetEngagementRisksQuery, EngagementDashboardPage>
{
    public async Task<EngagementDashboardPage> Handle(GetEngagementRisksQuery request, CancellationToken ct)
    {
        InsightsAuthorization.RequireMemberSupport(actor, request.TenantId); ReportingRules.Page(request.Page, request.Size);
        ReportingRules.Require(EngagementSort.Valid(request.Filter?.Sort ?? EngagementSort.Name));
        var roster = await members.InTenantAsync(request.TenantId, ct);
        return await store.RisksAsync(request.TenantId, request.Page, request.Size, roster, ct, request.Filter);
    }
}
