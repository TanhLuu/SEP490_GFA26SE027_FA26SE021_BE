

namespace BizConnect.CompanyMembership.Domain.Enums;

// Closed values are stored as canonical strings and enforced by database CHECKs.
public enum CompanyStatus
{
    PENDING_VERIFICATION,
    ACTIVE,
    SUSPENDED,
    DEACTIVATED
}
