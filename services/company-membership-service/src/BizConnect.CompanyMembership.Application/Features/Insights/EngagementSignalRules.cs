using BizConnect.CompanyMembership.Domain.Entities;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementSignals;
namespace BizConnect.CompanyMembership.Application.Features.Insights;
public static class EngagementSignalRules
{
    public static Guid[] VersionIds(ReadEngagementSignalsQuery r, MembershipPackageSubscription[] terms)
    {
        // Preserve eligibility that existed in the assessment window even after the term has expired.
        var overlapping = terms.Where(x => EngagementMembershipFacts.Overlaps(x, r.Start, r.End)).ToArray();
        if (overlapping.Length > 64)
            throw new BizConnect.CompanyMembership.Application.Common.BusinessException(503, "ENGAGEMENT_MEMBERSHIP_PERIOD_LIMIT");
        var versionIds = overlapping.Select(x => x.PackageVersionId).Distinct().ToArray();
        return versionIds;
    }

    public static EngagementSignals Project(ReadEngagementSignalsQuery r, EngagementSignalSnapshot data)
    {
        var terms = data.Terms;
        var versions = data.Versions;
        var captured = data.Captured;
        var memberId = data.MemberId;
        var overlapping = terms.Where(x => EngagementMembershipFacts.Overlaps(x, r.Start, r.End)).ToArray();
        var periods = overlapping.Select(t => new EngagementMembershipPeriod(t.StartsAt!.Value < r.Start ? r.Start : t.StartsAt.Value, t.EndsAt!.Value > r.End ? r.End : t.EndsAt.Value, versions[t.PackageVersionId].PackageId)).ToArray();
        var mayPublish = overlapping.Any(term => EngagementMembershipFacts.Includes(versions[term.PackageVersionId]));
        // An incoming connection can be accepted even when the outgoing request quota is zero.
        var availability = new Dictionary<string, bool>(StringComparer.Ordinal)
        {
            ["EVENTS_ATTENDED"] = overlapping.Length > 0,
            ["COMMUNITY_PARTICIPATIONS"] = overlapping.Length > 0,
            ["B2B_POSTS_PUBLISHED"] = mayPublish,
            ["B2B_CONNECTIONS_MADE"] = overlapping.Length > 0
        };
        var renewal = EngagementMembershipFacts.Renewal(terms, captured, r.ExpiringWithinDays);
        return new(r.Tenant, r.Company, r.Start, r.End, captured, new Dictionary<string, decimal>(), memberId, availability, renewal, periods);
    }
}
