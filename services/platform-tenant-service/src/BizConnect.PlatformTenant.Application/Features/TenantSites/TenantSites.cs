using BizConnect.PlatformTenant.Domain.Entities;
using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites;
/// <summary>Public, unauthenticated view of an ACTIVE association portal: its public profile and what its landing page shows.</summary>
public sealed record TenantSiteView(Guid TenantId, string Subdomain, string DisplayName, string? ShortName, string? PrimaryColor, string? SecondaryColor, string? Description = null, string? ContactEmail = null, string? ContactPhone = null, string? AddressText = null, LandingSettingsView? Landing = null, string? LogoUrl = null, string? FaviconUrl = null);
/// <summary>Landing sections of the portal. IsDefault: no association choice saved yet; the platform defaults apply.</summary>
public sealed record LandingSettingsView(string? Tagline, bool ShowMemberCount, bool ShowPackages, bool ShowEvents, bool ShowNews, bool ShowFeaturedMembers, long Version, bool IsDefault);
public sealed record UpdateLandingSettingsRequest(long? ExpectedVersion, string? Tagline, bool ShowMemberCount, bool ShowPackages, bool ShowEvents, bool ShowNews, bool ShowFeaturedMembers);
/// <summary>SuggestedSubdomain: only while none is set, from the short name (else the tenant code), free and not reserved.</summary>
public sealed record TenantSubdomainView(Guid TenantId, string TenantCode, string? Subdomain, long Version, string? ShortName = null, string? SuggestedSubdomain = null, bool CanManageSubdomain = false);
public sealed record SetTenantSubdomainRequest(string? Subdomain, long ExpectedVersion);
/// <summary>Labels the platform keeps for itself (`TenantSites:ReservedSubdomains`); configuration, not code.</summary>
public interface ITenantSiteSettings
{
    IReadOnlySet<string> ReservedSubdomains { get; }

    /// <summary>Sections shown until an association saves its own choice (`TenantSites:LandingDefaults`).</summary>
    LandingSettingsView LandingDefaults { get; }
}

public interface ITenantSiteStore
{
    Task<TenantSiteView?> FindActiveAsync(string subdomain, CancellationToken ct);
    Task<TenantSubdomainView?> GetAsync(Guid tenantId, CancellationToken ct);
    Task<bool> IsTakenAsync(string subdomain, Guid exceptTenantId, CancellationToken ct);
    Task<LandingSettingsView?> GetLandingAsync(Guid tenantId, CancellationToken ct);
}

public interface ITenantSiteWriteStore
{
    Task<Tenant?> TenantAsync(Guid id, CancellationToken ct);
    Task<TenantLandingSettings?> LandingAsync(Guid id, CancellationToken ct);
    void Add(TenantLandingSettings settings);
    Task SaveSubdomainAsync(CancellationToken ct);
    Task SaveLandingAsync(CancellationToken ct);
}

public static partial class TenantSiteRules
{
    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{1,61}[a-z0-9])$", RegexOptions.CultureInvariant)]
    private static partial Regex Label();
    /// <summary>Turns free text such as "HHDN Hòa Bình" into a candidate label ("hhdn-hoa-binh"); null when too short.</summary>
    public static string? Slug(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var plain = new System.Text.StringBuilder();
        foreach (var c in text.Trim().Replace('đ', 'd').Replace('Đ', 'D').Normalize(System.Text.NormalizationForm.FormD))
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                plain.Append(c);
        var slug = Regex.Replace(plain.ToString().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        if (slug.Length > 63)
            slug = slug[..63].TrimEnd('-');
        return slug.Length >= 3 ? slug : null;
    }

    /// <summary>Lowercases and checks a DNS label of 3–63 characters; blank clears the portal.</summary>
    public static string? Normalize(string? value, IReadOnlySet<string> reserved)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var label = value.Trim().ToLowerInvariant();
        if (!Label().IsMatch(label))
            throw new ApplicationValidationException("Subdomain chỉ gồm chữ thường, số và dấu gạch ngang, dài 3–63 ký tự, không bắt đầu hay kết thúc bằng dấu gạch ngang.");
        if (reserved.Contains(label))
            throw new ApplicationValidationException("Subdomain này được dành riêng cho hệ thống.");
        return label;
    }
}
