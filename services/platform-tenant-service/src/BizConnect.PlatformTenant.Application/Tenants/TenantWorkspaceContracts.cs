
namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record UpdateTenantProfileRequest(
    string DisplayName,
    string? ShortName,
    string? Description,
    string? ContactEmail,
    string? ContactPhone,
    string? AddressText, DateTimeOffset? ExpectedUpdatedAt = null);

public sealed record UpdateTenantBrandingRequest(
    string? LogoObjectKey,
    string? FaviconObjectKey,
    string? PrimaryColor,
    string? SecondaryColor, DateTimeOffset? ExpectedUpdatedAt = null);
