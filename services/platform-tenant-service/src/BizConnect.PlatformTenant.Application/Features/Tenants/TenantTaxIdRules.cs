using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.Tenants;
/// <summary>An association's tax ID follows the tax authority's structure, like a company's: 10 digits whose last one
/// checks the first nine (weights 31, 29, 23, 19, 17, 13, 7, 5, 3; check = 10 - sum mod 11), or 13 digits written
/// 0123456789-001 for a dependent unit. Only new or changed values are checked.</summary>
public static class TenantTaxIdRules
{
    private static readonly int[] Weights = [31, 29, 23, 19, 17, 13, 7, 5, 3];

    /// <summary>Canonical form: trimmed, without spaces, a dependent unit's 13 digits stored with the dash.</summary>
    public static string Normalize(string value)
    {
        var clean = value.Trim().Replace(" ", "");
        return clean.Length == 13 && clean.All(char.IsAsciiDigit) ? clean[..10] + "-" + clean[10..] : clean;
    }

    /// <summary>Normalizes <paramref name="value"/> and requires a tax ID the authority can issue.</summary>
    public static string Issuable(string? value)
    {
        var taxId = Normalize(value ?? "");
        var shaped = taxId.Length is 10 or 14 && taxId[..10].All(char.IsAsciiDigit) &&
            (taxId.Length == 10 || taxId[10] == '-' && taxId[11..].All(char.IsAsciiDigit) && taxId[11..] != "000");
        if (!shaped || 10 - Weights.Select((weight, i) => weight * (taxId[i] - '0')).Sum() % 11 != taxId[9] - '0')
            throw new ApplicationValidationException("The tax ID must have 10 digits, or 13 for a dependent unit, with a valid check digit.", "TENANT_TAX_ID_INVALID");
        return taxId;
    }
}
