namespace BizConnect.PlatformTenant.Application.Features.TenantSites;
/// <summary>Public, unauthenticated view of an ACTIVE association portal: its public profile and what its landing page shows.</summary>
public sealed record TenantSiteView(Guid TenantId, string Subdomain, string DisplayName, string? ShortName, string? PrimaryColor, string? SecondaryColor, string? Description = null, string? ContactEmail = null, string? ContactPhone = null, string? AddressText = null, LandingSettingsView? Landing = null, string? LogoUrl = null, string? FaviconUrl = null);
