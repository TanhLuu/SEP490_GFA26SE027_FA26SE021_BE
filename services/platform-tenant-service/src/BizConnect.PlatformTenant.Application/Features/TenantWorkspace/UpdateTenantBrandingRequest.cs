namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
/// <summary>Legacy object-key members are accepted but ignored, including null. Image commands own those fields.</summary>
public sealed record UpdateTenantBrandingRequest(string? LogoObjectKey, string? FaviconObjectKey, string? PrimaryColor, string? SecondaryColor, DateTimeOffset? ExpectedUpdatedAt = null);
