using System.Globalization;
using System.Text;

namespace BizConnect.PlatformTenant.Domain.Services;

public static class TenantCodeGenerator
{
    private const int MaxLength = 50;
    private const int SuffixLength = 8;

    public static string Generate(string? preferredName, string legalName, Guid tenantId)
    {
        var source = string.IsNullOrWhiteSpace(preferredName) ? legalName : preferredName;
        var normalized = source.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        var previousWasSeparator = false;
        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character)
                == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsAsciiLetterOrDigit(character))
            {
                builder.Append(char.ToUpperInvariant(character));
                previousWasSeparator = false;
            }
            else if (!previousWasSeparator && builder.Length > 0)
            {
                builder.Append('-');
                previousWasSeparator = true;
            }
        }

        var baseCode = builder.ToString().Trim('-');
        if (string.IsNullOrEmpty(baseCode))
        {
            baseCode = "TENANT";
        }

        var suffix = tenantId.ToString("N")[..SuffixLength].ToUpperInvariant();
        var maxBaseLength = MaxLength - SuffixLength - 1;
        if (baseCode.Length > maxBaseLength)
        {
            baseCode = baseCode[..maxBaseLength].TrimEnd('-');
        }

        return $"{baseCode}-{suffix}";
    }
}
