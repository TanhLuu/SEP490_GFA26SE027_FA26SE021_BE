using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Linq.Expressions;

namespace BizConnect.CompanyMembership.Application.Features.Insights;
public static class EngagementMembershipFacts
{
    // Expired paid members remain visible for renewal follow-up; departed and never-approved members do not.
    public static readonly Expression<Func<Membership, bool>> AssessmentCandidate = member => member.Status == MembershipStatus.ACTIVE || member.Status == MembershipStatus.EXPIRED;
    public static bool Overlaps(MembershipPackageSubscription term, DateTimeOffset start, DateTimeOffset end) => term.Status == PackageSubscriptionStatus.PAID && term.StartsAt < end &&
        term.StartsAt < (term.ReplacedAt ?? term.EndsAt) && (term.ReplacedAt ?? term.EndsAt) > start;
    public static bool Includes(MembershipPackageVersion version) => version.MaxOpenBusinessNeeds != 0;
    public static MembershipRenewal Renewal(IReadOnlyList<MembershipPackageSubscription> terms, DateTimeOffset now, int horizonDays)
    {
        if (horizonDays is < 0 or > 366)
            throw new ArgumentOutOfRangeException(nameof(horizonDays));
        var paid = terms.Where(x => x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt != null && x.EndsAt != null && x.StartsAt < x.EndsAt).ToArray();
        var current = paid.Where(x => x.StartsAt <= now && now < x.EndsAt).OrderBy(x => x.EndsAt).FirstOrDefault();
        if (current?.EndsAt is { } ends)
        {
            // A prepaid later term counts as renewal only when it continues the current term without a gap.
            var renewed = paid.Any(x => x.StartsAt > now && x.StartsAt <= ends && x.EndsAt > ends);
            return new(ends <= now.AddDays(horizonDays) && !renewed ? "EXPIRING" : "ACTIVE", ends, renewed);
        }

        var expired = paid.Where(x => x.EndsAt <= now).OrderByDescending(x => x.EndsAt).FirstOrDefault();
        return expired is null ? new("NONE", null, false) : new("EXPIRED", expired.EndsAt, false);
    }
}
