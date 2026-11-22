

namespace BizConnect.CompanyMembership.Domain.Enums;

/// <summary>A purchased package term: PENDING until its invoice is paid, PAID once it counts, VOID when it never will.</summary>
public enum PackageSubscriptionStatus
{
    PENDING,
    PAID,
    VOID
}
