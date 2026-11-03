namespace BizConnect.PlatformTenant.Domain.Enums;

/// <summary>Who changed a profile value: the association itself (free values) or the platform's approval of a request.</summary>
public enum TenantProfileChangeSource
{
    TENANT_EDIT,
    REQUEST_APPROVED
}
