namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
public sealed record UpdateTenantBrandingRequest(string? PrimaryColor, string? SecondaryColor, DateTimeOffset? ExpectedUpdatedAt = null);
