using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>A tenant's Boolean preference for a canonical platform feature.</summary>
public sealed class TenantSetting
{
    private TenantSetting() { }
    public Guid TenantSettingId { get; private set; }
    public Guid TenantId { get; private set; }
    public string SettingKey { get; private set; } = string.Empty;
    public bool IsEnabled { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public Tenant Tenant { get; private set; } = null!;

    public static TenantSetting Create(Guid tenantId, string? settingKey, bool isEnabled, DateTimeOffset updatedAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        var key = Guard.Required(settingKey, 120, nameof(SettingKey));
        if (!Regex.IsMatch(key, @"^feature\.[A-Z][A-Z0-9_]*\.enabled$"))
            throw new DomainValidationException("Only canonical feature preferences are supported.");
        return new TenantSetting { TenantSettingId = Guid.NewGuid(), TenantId = tenantId, SettingKey = key,
            IsEnabled = isEnabled, UpdatedAt = updatedAt.ToUniversalTime() };
    }

    public void Update(bool isEnabled, DateTimeOffset updatedAt)
    {
        IsEnabled = isEnabled;
        UpdatedAt = updatedAt.ToUniversalTime();
    }
}
