
namespace BizConnect.PlatformTenant.Application.Tenants;

/// <summary>The description is the only value an association changes freely; identity and contacts need a change request.
/// Unknown members are refused so an old client sending identity values gets an error instead of a silent no-op.</summary>
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateTenantProfileRequest(string? Description, DateTimeOffset? ExpectedUpdatedAt = null);

public sealed record UpdateTenantBrandingRequest(
    string? LogoObjectKey,
    string? FaviconObjectKey,
    string? PrimaryColor,
    string? SecondaryColor, DateTimeOffset? ExpectedUpdatedAt = null);
