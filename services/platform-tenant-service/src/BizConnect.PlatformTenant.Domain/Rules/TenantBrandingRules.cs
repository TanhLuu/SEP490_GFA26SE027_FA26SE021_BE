

using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class TenantBrandingRules
{
    public static TenantBranding Create(
        Guid tenantId,
        string? logoObjectKey,
        string? faviconObjectKey,
        string? primaryColor,
        string? secondaryColor,
        DateTimeOffset updatedAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantBranding.TenantId));
        return new TenantBranding
        {
            TenantId = tenantId,
            LogoObjectKey = Guard.Optional(logoObjectKey, 500, nameof(TenantBranding.LogoObjectKey)),
            FaviconObjectKey = Guard.Optional(faviconObjectKey, 500, nameof(TenantBranding.FaviconObjectKey)),
            PrimaryColor = Guard.Optional(primaryColor, 20, nameof(TenantBranding.PrimaryColor)),
            SecondaryColor = Guard.Optional(secondaryColor, 20, nameof(TenantBranding.SecondaryColor)),
            UpdatedAt = ProfileValidation.Timestamp(updatedAt)
        };
    }
    public static void Update(this TenantBranding tenantBranding, 
        string? logoObjectKey,
        string? faviconObjectKey,
        string? primaryColor,
        string? secondaryColor,
        DateTimeOffset updatedAt)
    {
        tenantBranding.LogoObjectKey = Guard.Optional(logoObjectKey, 500, nameof(tenantBranding.LogoObjectKey));
        tenantBranding.FaviconObjectKey = Guard.Optional(faviconObjectKey, 500, nameof(tenantBranding.FaviconObjectKey));
        tenantBranding.PrimaryColor = Guard.Optional(primaryColor, 20, nameof(tenantBranding.PrimaryColor));
        tenantBranding.SecondaryColor = Guard.Optional(secondaryColor, 20, nameof(tenantBranding.SecondaryColor));
        tenantBranding.UpdatedAt = ProfileValidation.NextTimestamp(tenantBranding.UpdatedAt, updatedAt);
    }
    public static void SetImage(this TenantBranding tenantBranding, bool favicon, string? key, string? contentType, string? checksum, int? size, DateTimeOffset now)
    {
        if (favicon)
        {
            tenantBranding.FaviconObjectKey = Guard.Optional(key, 500, nameof(tenantBranding.FaviconObjectKey));
            tenantBranding.FaviconContentType = contentType;
            tenantBranding.FaviconChecksum = checksum;
            tenantBranding.FaviconSize = size;
        }
        else
        {
            tenantBranding.LogoObjectKey = Guard.Optional(key, 500, nameof(tenantBranding.LogoObjectKey));
            tenantBranding.LogoContentType = contentType;
            tenantBranding.LogoChecksum = checksum;
            tenantBranding.LogoSize = size;
        }
        tenantBranding.UpdatedAt = ProfileValidation.NextTimestamp(tenantBranding.UpdatedAt, now);
    }
}
