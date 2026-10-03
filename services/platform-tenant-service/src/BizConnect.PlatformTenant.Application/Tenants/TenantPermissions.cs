namespace BizConnect.PlatformTenant.Application.Tenants;

public static class TenantPermissions
{
    public const string ProfileRead = "TENANT_PROFILE_READ";
    public const string ProfileUpdate = "TENANT_PROFILE_UPDATE";
    public const string BrandingRead = "TENANT_BRANDING_READ";
    public const string BrandingUpdate = "TENANT_BRANDING_UPDATE";
    public const string SettingRead = "TENANT_SETTING_READ";
    public const string SettingUpdate = "TENANT_SETTING_UPDATE";
    public const string FeatureRead = "TENANT_FEATURE_READ";
    public const string FeatureConfigure = "TENANT_FEATURE_CONFIGURE";
    public const string QuotaRead = "TENANT_QUOTA_READ";
    public const string UsageRead = "TENANT_USAGE_READ";
    public const string SubscriptionRead = "TENANT_SUBSCRIPTION_READ";
    public const string SubscriptionManage = "TENANT_SUBSCRIPTION_MANAGE";
    public const string SupportRead = "TENANT_SUPPORT_READ";
    public const string SupportCreate = "TENANT_SUPPORT_CREATE";
    public const string SupportCancel = "TENANT_SUPPORT_CANCEL";
    public const string ExportRead = "TENANT_EXPORT_READ";
    public const string ExportRequest = "TENANT_EXPORT_REQUEST";

    public static bool IsKnown(string permission) => permission is
        ProfileRead or ProfileUpdate or BrandingRead or BrandingUpdate or SettingRead or SettingUpdate
        or FeatureRead or FeatureConfigure or QuotaRead or UsageRead or SubscriptionRead or SubscriptionManage
        or SupportRead or SupportCreate or SupportCancel or ExportRead or ExportRequest;
}
