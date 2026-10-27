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

/// <summary>Who changed a profile value: the association itself (free values) or the platform's approval of a request.</summary>
public enum TenantProfileChangeSource
{
    TENANT_EDIT,
    REQUEST_APPROVED
}
