using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Rules;

public static class MembershipApplicationRules
{
    public static bool Transition(MembershipApplicationStatus from, MembershipApplicationStatus to) => (from, to) switch
    {
        (MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.REJECTED or MembershipApplicationStatus.APPROVED) => true,
        // The company takes back a request the association has not decided.
        (MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.WITHDRAWN) => true,
        (MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.EXPIRED) => true,
        _ => false
    };

    /// <summary>A request is sent when it is created and the association has 30 days to decide.</summary>
    public static DateTimeOffset ReviewDeadline(DateTimeOffset sentAt) => MembershipInvitationRules.ThirtiethDayEnd(sentAt);

    /// <summary>Applies the review deadline: a request still waiting after it reads as EXPIRED. The change is kept
    /// when the entity is saved afterwards; reads alone never write.</summary>
    public static MembershipApplication Settle(MembershipApplication application, DateTimeOffset now)
    {
        if (application.Status == MembershipApplicationStatus.SUBMITTED && application.ExpiresAt <= now)
            application.Status = MembershipApplicationStatus.EXPIRED;
        return application;
    }
}
