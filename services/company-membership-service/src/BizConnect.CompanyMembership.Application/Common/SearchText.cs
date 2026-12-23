using System.Globalization;
using System.Text;

namespace BizConnect.CompanyMembership.Application.Common;

/// <summary>Name search ignores letter case and Vietnamese tone marks: "cong ty" finds "Công ty".</summary>
public static class SearchText
{
    public static string Fold(string value) => new string(value.Trim().Normalize(NormalizationForm.FormD)
        .Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
        .ToArray()).ToLowerInvariant().Replace('đ', 'd');
}
