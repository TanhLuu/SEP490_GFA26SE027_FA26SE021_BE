using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.AiContext;
public static class AiMembershipSnapshotRules
{
    public static bool Eligible(Membership member, Company company) => member.Status == MembershipStatus.ACTIVE && (member.EndsAt is null || member.EndsAt > DateTimeOffset.UtcNow) && company.Status == CompanyStatus.ACTIVE;
    public static AiMembershipSnapshot Project(Guid tenant, Company company, Membership member, bool eligible, IReadOnlyList<string> industries) => new(tenant, company.CompanyId, member.MembershipId, company.Version, member.Version, eligible, eligible ? company.DisplayName : null, eligible ? company.Description : null, industries.Select(x => Clip(x, 160)).ToArray());
    private static string Clip(string value, int size) => string.Concat(value.EnumerateRunes().Take(size).Select(x => x.ToString()));
}
