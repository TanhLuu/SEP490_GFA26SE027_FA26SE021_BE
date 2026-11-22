namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings;

public static class TenantFeaturePermissions
{
    // IAM grants this only to SYSTEM SUPER_ADMIN at PLATFORM scope; never delegable to a tenant role.
    public const string Configure = "TENANT_FEATURE_CONFIGURE";
}
