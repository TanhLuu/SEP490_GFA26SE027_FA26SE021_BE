

namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>What the association's public portal page shows. Content itself comes from the profile and owner services.</summary>
/// <summary>What the association's public portal page shows. Content itself comes from the profile and owner services.</summary>
public sealed class TenantLandingSettings
{
    public Guid TenantId { get; set; }
    public string? Tagline { get; set; }
    public bool ShowMemberCount { get; set; }
    public bool ShowPackages { get; set; }
    public bool ShowEvents { get; set; }
    public bool ShowNews { get; set; }
    public bool ShowFeaturedMembers { get; set; }
    public long Version { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
