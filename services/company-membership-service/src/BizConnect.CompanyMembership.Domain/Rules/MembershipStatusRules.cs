using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Rules;

public static class MembershipStatusRules
{
    public static bool Transition(MembershipStatus from, MembershipStatus to) => to == MembershipStatus.SUSPENDED && from == MembershipStatus.ACTIVE || to == MembershipStatus.CANCELLED && from != MembershipStatus.CANCELLED;
}
