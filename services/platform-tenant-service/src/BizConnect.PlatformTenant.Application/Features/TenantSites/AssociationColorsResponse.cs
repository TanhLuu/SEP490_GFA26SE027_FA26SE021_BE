namespace BizConnect.PlatformTenant.Application.Features.TenantSites;
public sealed record AssociationColorsResponse(Guid TenantId, string? PrimaryColor, string? SecondaryColor, string? DisplayName = null, string? Subdomain = null, string? LogoUrl = null);
