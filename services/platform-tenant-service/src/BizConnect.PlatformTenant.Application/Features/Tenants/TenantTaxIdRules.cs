using BizConnect.PlatformTenant.Application.Common;
using BizConnect.Validation;

namespace BizConnect.PlatformTenant.Application.Features.Tenants;
/// <summary>An association's tax ID follows the tax authority's structure, like a company's (<see cref="VietnamTaxId"/>):
/// 10 digits with a valid check digit, or 13 digits written 0123456789-001 for a dependent unit. Only new or changed
/// values are checked.</summary>
public static class TenantTaxIdRules
{
    /// <summary>Canonical form: no whitespace, a dependent unit's 13 digits stored with the dash.</summary>
    public static string Normalize(string value) => VietnamTaxId.Normalize(value);

    /// <summary>Normalizes <paramref name="value"/> and requires a tax ID the authority can issue.</summary>
    public static string Issuable(string? value)
    {
        var taxId = VietnamTaxId.Normalize(value);
        if (!VietnamTaxId.IsIssuable(taxId))
            throw new ApplicationValidationException("The tax ID must have 10 digits, or 13 for a dependent unit, with a valid check digit.", "TENANT_TAX_ID_INVALID");
        return taxId;
    }
}
