
namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record UpdateTenantProfileRequest(
    string DisplayName,
    string? ShortName,
    string? Description,
    string? WebsiteUrl,
    string? ContactEmail,
    string? ContactPhone,
    string? AddressText);

public sealed record UpdateTenantBrandingRequest(
    string? LogoObjectKey,
    string? FaviconObjectKey,
    string? PrimaryColor,
    string? SecondaryColor);
