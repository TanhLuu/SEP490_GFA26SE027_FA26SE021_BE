

using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class TenantLandingSettingsRules
{
    public static TenantLandingSettings Create(Guid tenantId) => new() { TenantId = tenantId };
    public static void Change(this TenantLandingSettings tenantLandingSettings, string? tagline, bool showMemberCount, bool showPackages, bool showEvents, bool showNews,
        bool showFeaturedMembers, DateTimeOffset changedAt)
    {
        var text = string.IsNullOrWhiteSpace(tagline) ? null : tagline.Trim();
        if (text is { Length: > 200 } || text?.Any(char.IsControl) == true)
        {
            throw new DomainValidationException("Câu giới thiệu tối đa 200 ký tự và không chứa ký tự điều khiển.");
        }

        tenantLandingSettings.Tagline = text;
        tenantLandingSettings.ShowMemberCount = showMemberCount;
        tenantLandingSettings.ShowPackages = showPackages;
        tenantLandingSettings.ShowEvents = showEvents;
        tenantLandingSettings.ShowNews = showNews;
        tenantLandingSettings.ShowFeaturedMembers = showFeaturedMembers;
        tenantLandingSettings.UpdatedAt = changedAt.ToUniversalTime();
        tenantLandingSettings.Version++;
    }
}
