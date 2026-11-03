using MediatR;

using BizConnect.CompanyMembership.Application.Features.Community;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityMembership;
public sealed class GetCommunityMembershipQueryHandler(ICommunityLookupReader reader) : IRequestHandler<GetCommunityMembershipQuery, MembershipContext>
{
    public Task<MembershipContext> Handle(GetCommunityMembershipQuery q, CancellationToken ct) => reader.ContextAsync(q.TenantId, q.CompanyId, (usable, member) =>
    {
        var active = usable && member?.Status == BizConnect.CompanyMembership.Domain.Enums.MembershipStatus.ACTIVE && (member.EndsAt is null || member.EndsAt > DateTimeOffset.UtcNow);
        // Preserve historical membership identity even when inactive: vote eligibility was frozen at OPEN.
        return new MembershipContext(q.TenantId, q.CompanyId, usable, member?.MembershipId, active, active && member!.PackageId is { } packageId ? [packageId] : []);
    }, ct);
}
