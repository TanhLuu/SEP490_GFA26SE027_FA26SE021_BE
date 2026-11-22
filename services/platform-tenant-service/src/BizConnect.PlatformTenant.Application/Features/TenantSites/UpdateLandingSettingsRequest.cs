namespace BizConnect.PlatformTenant.Application.Features.TenantSites;
public sealed record UpdateLandingSettingsRequest(long? ExpectedVersion, string? Tagline, bool ShowMemberCount, bool ShowPackages, bool ShowEvents, bool ShowNews, bool ShowFeaturedMembers);
