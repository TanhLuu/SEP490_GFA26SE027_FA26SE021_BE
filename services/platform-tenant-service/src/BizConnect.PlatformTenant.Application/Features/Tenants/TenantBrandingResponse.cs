using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.Tenants;
public sealed record TenantBrandingResponse(string? LogoObjectKey, string? FaviconObjectKey, string? PrimaryColor, string? SecondaryColor, DateTimeOffset UpdatedAt, string? LogoUrl = null, string? FaviconUrl = null)
{
    public static TenantBrandingResponse From(TenantBranding branding) => new(branding.LogoObjectKey, branding.FaviconObjectKey, branding.PrimaryColor, branding.SecondaryColor, branding.UpdatedAt, ImageUrl(branding, false), ImageUrl(branding, true));
    private static string? ImageUrl(TenantBranding branding, bool favicon)
    {
        var checksum = favicon ? branding.FaviconChecksum : branding.LogoChecksum;
        var key = favicon ? branding.FaviconObjectKey : branding.LogoObjectKey;
        if (key is null || checksum is null)
            return null;
        var kind = favicon ? "favicon" : "logo";
        return branding.Tenant?.Subdomain is { } subdomain && branding.Tenant.Status == TenantStatus.ACTIVE ? $"/platform-tenant/api/public/tenant-sites/{subdomain}/{kind}?v={checksum}" : $"/platform-tenant/api/tenants/{branding.TenantId:D}/branding/{kind}/view?v={checksum}";
    }
}
