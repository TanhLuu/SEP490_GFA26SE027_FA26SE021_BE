using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Rules;

public static class MembershipApplicationRules
{
    public static bool Transition(MembershipApplicationStatus from, MembershipApplicationStatus to) => (from, to) switch
    {
        (MembershipApplicationStatus.DRAFT, MembershipApplicationStatus.SUBMITTED) => true,
        (MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.REJECTED or MembershipApplicationStatus.APPROVED) => true,
        // The company takes back a request the association has not decided.
        (MembershipApplicationStatus.DRAFT or MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.WITHDRAWN) => true,
        _ => false
    };
}
