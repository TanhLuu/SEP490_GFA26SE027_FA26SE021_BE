

namespace BizConnect.CompanyMembership.Domain.Enums;

public enum BusinessRegistrationStatus
{
    DRAFT,
    SUBMITTED,
    UNDER_REVIEW, // Historical records only.
    NEED_MORE_INFO,
    APPROVED,
    CANCELLED // Closed before approval; kept for history, never reopened.
}
