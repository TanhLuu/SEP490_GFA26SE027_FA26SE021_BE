using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadMemberOpportunities;
/// <summary>
/// Events starting within <see cref="Horizon"/> the company has not registered for, and open surveys and votes it has not
/// taken part in. PackageIds: the membership's current packages (survey audiences); MembershipId: vote eligibility.
/// </summary>
public sealed record ReadMemberOpportunitiesQuery(Guid Tenant, Guid Company, Guid? MembershipId, IReadOnlyList<Guid> PackageIds)
    : IRequest<MemberOpenOpportunities>
{
    public static readonly TimeSpan Horizon = TimeSpan.FromDays(60);
    public const int Take = 3;
}
