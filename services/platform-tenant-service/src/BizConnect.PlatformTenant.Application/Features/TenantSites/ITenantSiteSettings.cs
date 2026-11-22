namespace BizConnect.PlatformTenant.Application.Features.TenantSites;
/// <summary>Labels the platform keeps for itself (`TenantSites:ReservedSubdomains`); configuration, not code.</summary>
public interface ITenantSiteSettings
{
    IReadOnlySet<string> ReservedSubdomains { get; }

    /// <summary>Sections shown until an association saves its own choice (`TenantSites:LandingDefaults`).</summary>
    LandingSettingsView LandingDefaults { get; }
}
