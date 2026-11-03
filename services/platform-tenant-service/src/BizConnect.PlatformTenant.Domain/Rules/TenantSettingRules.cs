using System.Text.RegularExpressions;

using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class TenantSettingRules
{
    public static TenantSetting Create(Guid tenantId, string? settingKey, bool isEnabled, DateTimeOffset updatedAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantSetting.TenantId));
        var key = Guard.Required(settingKey, 120, nameof(TenantSetting.SettingKey));
        if (!Regex.IsMatch(key, @"^feature\.[A-Z][A-Z0-9_]*\.enabled$"))
            throw new DomainValidationException("Only canonical feature preferences are supported.");
        return new TenantSetting { TenantSettingId = Guid.NewGuid(), TenantId = tenantId, SettingKey = key,
            IsEnabled = isEnabled, UpdatedAt = updatedAt.ToUniversalTime() };
    }
    public static void Update(this TenantSetting tenantSetting, bool isEnabled, DateTimeOffset updatedAt)
    {
        tenantSetting.IsEnabled = isEnabled;
        tenantSetting.UpdatedAt = updatedAt.ToUniversalTime();
    }
}
