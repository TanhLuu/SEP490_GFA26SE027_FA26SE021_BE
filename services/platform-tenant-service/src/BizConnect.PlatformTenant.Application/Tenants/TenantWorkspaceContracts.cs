
namespace BizConnect.PlatformTenant.Application.Tenants;

/// <summary>The description is the only value an association changes freely; identity and contacts need a change request.
/// Unknown members are refused so an old client sending identity values gets an error instead of a silent no-op.</summary>
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateTenantProfileRequest(string? Description, DateTimeOffset? ExpectedUpdatedAt = null);

/// <summary>Legacy object-key members are accepted but ignored, including null. Image commands own those fields.</summary>
public sealed record UpdateTenantBrandingRequest(
    string? LogoObjectKey,
    string? FaviconObjectKey,
    string? PrimaryColor,
    string? SecondaryColor, DateTimeOffset? ExpectedUpdatedAt = null);
