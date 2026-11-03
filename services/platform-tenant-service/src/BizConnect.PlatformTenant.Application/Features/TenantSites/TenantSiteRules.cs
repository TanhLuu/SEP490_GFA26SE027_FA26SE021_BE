using System.Text.RegularExpressions;
using System.Text;
using System.Globalization;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites;
public static partial class TenantSiteRules
{
    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{1,61}[a-z0-9])$", RegexOptions.CultureInvariant)]
    private static partial Regex Label();
    /// <summary>Turns free text such as "HHDN Hòa Bình" into a candidate label ("hhdn-hoa-binh"); null when too short.</summary>
    public static string? Slug(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var plain = new StringBuilder();
        foreach (var c in text.Trim().Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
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
