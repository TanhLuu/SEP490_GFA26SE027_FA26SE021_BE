namespace BizConnect.PlatformTenant.Domain.Enums;

public enum TenantExportPackageStatus
{
    REQUESTED,
    GENERATING,
    READY,
    DOWNLOADED,
    EXPIRED,
    FAILED
}
