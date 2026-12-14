using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
public static class TenantWorkspaceRules
{
    internal static TenantProfileResponse MapProfile(TenantProfile profile) => new(profile.DisplayName, profile.ShortName, profile.Description, profile.ContactEmail, profile.ContactPhone, profile.AddressText, profile.UpdatedAt, // Loaded with its tenant, so the subdomain comes from the same row.
 profile.Tenant?.Subdomain, profile.Tenant?.LegalName, profile.Tenant?.TaxId);
    internal static void ValidateColor(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;
        var color = value.Trim();
        if (color.Length != 7 || color[0] != '#' || !color.Skip(1).All(Uri.IsHexDigit))
            throw new ApplicationValidationException($"{name} must be a hexadecimal color in #RRGGBB format.");
    }

    internal static TenantBrandingResponse MapBranding(TenantBranding branding) => TenantBrandingResponse.From(branding);
}
