using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetMemberCareActions;

public sealed class GetMemberCareActionsQueryHandler(ICurrentActor actor, IInsightsPackagePolicy policy, IEngagementTenantMembers roster,
    IEngagementFlagStore flags, IMemberOpportunities opportunities, TimeProvider clock) : IRequestHandler<GetMemberCareActionsQuery, MemberCareActionsView>
{
    public async Task<MemberCareActionsView> Handle(GetMemberCareActionsQuery request, CancellationToken ct)
    {
        InsightsAuthorization.RequireMemberSupport(actor, request.TenantId);
        ReportingRules.Require(request.CompanyId != Guid.Empty, "INVALID_SUBJECT");
        await policy.RequireAsync(request.TenantId, "ADVANCED_ANALYTICS", ct);
        var member = (await roster.InTenantAsync(request.TenantId, ct)).FirstOrDefault(m => m.CompanyId == request.CompanyId)
            ?? throw new InsightsFailure(InsightsFailureKind.NotFound, "MEMBERSHIP_NOT_FOUND");
        var flag = await flags.LatestForAsync(request.TenantId, request.CompanyId, ct);
        // A flag of an earlier membership does not explain this one.
        if (flag?.MembershipId != member.MembershipId) flag = null;
        var open = await opportunities.ReadAsync(request.TenantId, request.CompanyId, ct);
        var now = clock.GetUtcNow();
        string?[] missing = [open.Term is null ? "MEMBERSHIP" : null, open.Community is null ? "COMMUNITY" : null, open.Trade is null ? "B2B" : null];
        return new(request.CompanyId, now, CareActionRules.Build(flag, open, now), missing.OfType<string>().ToArray());
    }
}
