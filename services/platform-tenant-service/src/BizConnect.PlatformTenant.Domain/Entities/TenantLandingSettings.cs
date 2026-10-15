using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>What the association's public portal page shows. Content itself comes from the profile and owner services.</summary>
public sealed class TenantLandingSettings
{
    private TenantLandingSettings()
    {
    }

    public Guid TenantId { get; private set; }

    public string? Tagline { get; private set; }

    public bool ShowMemberCount { get; private set; }

    public bool ShowPackages { get; private set; }

    public bool ShowEvents { get; private set; }

    public bool ShowNews { get; private set; }

    public bool ShowFeaturedMembers { get; private set; }

    public long Version { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static TenantLandingSettings Create(Guid tenantId) => new() { TenantId = tenantId };

    public void Change(string? tagline, bool showMemberCount, bool showPackages, bool showEvents, bool showNews,
        bool showFeaturedMembers, DateTimeOffset changedAt)
    {
        var text = string.IsNullOrWhiteSpace(tagline) ? null : tagline.Trim();
        if (text is { Length: > 200 } || text?.Any(char.IsControl) == true)
        {
            throw new DomainValidationException("Câu giới thiệu tối đa 200 ký tự và không chứa ký tự điều khiển.");
        }

        Tagline = text;
        ShowMemberCount = showMemberCount;
        ShowPackages = showPackages;
        ShowEvents = showEvents;
        ShowNews = showNews;
        ShowFeaturedMembers = showFeaturedMembers;
        UpdatedAt = changedAt.ToUniversalTime();
        Version++;
    }
}
