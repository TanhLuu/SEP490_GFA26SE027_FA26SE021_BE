

using BizConnect.PlatformTenant.Application.Features.TenantSites;

using Microsoft.Extensions.Configuration;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;

public sealed class ConfiguredTenantSiteSettings(IConfiguration configuration) : ITenantSiteSettings
{
    public IReadOnlySet<string> ReservedSubdomains { get; } = (configuration.GetSection("TenantSites:ReservedSubdomains").Get<string[]>() ?? []).Select(x => x.Trim().ToLowerInvariant()).Where(x => x.Length > 0).ToHashSet(StringComparer.Ordinal);
    public LandingSettingsView LandingDefaults { get; } = new(null, configuration.GetValue("TenantSites:LandingDefaults:ShowMemberCount", false), configuration.GetValue("TenantSites:LandingDefaults:ShowPackages", false), configuration.GetValue("TenantSites:LandingDefaults:ShowEvents", false), configuration.GetValue("TenantSites:LandingDefaults:ShowNews", false), configuration.GetValue("TenantSites:LandingDefaults:ShowFeaturedMembers", false), 0, true);
}
