namespace BizConnect.PlatformTenant.Domain.Enums;

/// <summary>
/// DRAFT: the association is preparing it; SUBMITTED: waiting for the platform; NEED_MORE_INFO: the platform asked for more.
/// APPROVED, REJECTED and CANCELLED are final.
/// </summary>
public enum AssociationVerificationStatus
{
    DRAFT,
    SUBMITTED,
    NEED_MORE_INFO,
    APPROVED,
    REJECTED,
    CANCELLED
}
