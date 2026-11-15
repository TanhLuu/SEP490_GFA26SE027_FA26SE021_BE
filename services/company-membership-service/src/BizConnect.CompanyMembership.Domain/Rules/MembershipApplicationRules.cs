using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Rules;

public static class MembershipApplicationRules
{
    public static bool Editable(MembershipApplicationStatus state) => state is MembershipApplicationStatus.DRAFT;

    public static bool Transition(MembershipApplicationStatus from, MembershipApplicationStatus to) => (from, to) switch
    {
        (MembershipApplicationStatus.DRAFT, MembershipApplicationStatus.SUBMITTED) => true,
        (MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.REJECTED or MembershipApplicationStatus.APPROVED) => true,
        // The company takes back a request the association has not decided.
        (MembershipApplicationStatus.DRAFT or MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.WITHDRAWN) => true,
        _ => false
    };

    public static bool PackageSelectable(Guid tenantId, MembershipPackage package) => package.TenantId == tenantId && package.Status == ActiveStatus.ACTIVE;
}
