

namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>A tenant's Boolean preference for a canonical platform feature.</summary>
/// <summary>A tenant's Boolean preference for a canonical platform feature.</summary>
public sealed class TenantSetting
{
    public Guid TenantSettingId { get; set; }
    public Guid TenantId { get; set; }
    public string SettingKey { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Tenant Tenant { get; set; } = null!;
}
