

namespace BizConnect.CompanyMembership.Domain.Enums;

public enum MembershipApplicationStatus
{
    SUBMITTED,
    APPROVED,
    REJECTED,
    WITHDRAWN,
    /// <summary>The association did not decide before the review deadline; the company may apply again.</summary>
    EXPIRED
}
