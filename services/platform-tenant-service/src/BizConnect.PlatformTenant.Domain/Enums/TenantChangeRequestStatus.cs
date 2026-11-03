namespace BizConnect.PlatformTenant.Domain.Enums;

/// <summary>AWAITING_TENANT: drafting, supplementing or recalled; SUBMITTED: waiting for the platform; the rest are final.</summary>
public enum TenantChangeRequestStatus
{
    AWAITING_TENANT,
    SUBMITTED,
    APPROVED,
    REJECTED,
    CANCELLED
}
