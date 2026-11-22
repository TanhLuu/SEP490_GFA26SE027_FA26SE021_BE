namespace BizConnect.PlatformTenant.Application.Features.TenantSites;
/// <summary>Landing sections of the portal. IsDefault: no association choice saved yet; the platform defaults apply.</summary>
public sealed record LandingSettingsView(string? Tagline, bool ShowMemberCount, bool ShowPackages, bool ShowEvents, bool ShowNews, bool ShowFeaturedMembers, long Version, bool IsDefault);
