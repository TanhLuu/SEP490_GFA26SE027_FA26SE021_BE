using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.Tenants.Rules;

/// <summary>The shared tax ID cases: the same list is in Company &amp; Membership's TaxIdRulesTests.</summary>
public sealed class TenantTaxIdRulesTests
{
    public static TheoryData<string, string> Issuable => new()
    {
        { "0300588569", "0300588569" },
        { "0100109106", "0100109106" },
        { "0101248141", "0101248141" },
        { "0300588569-001", "0300588569-001" },
        { "0300588569999", "0300588569-999" },
        { " 0300 588 569 ", "0300588569" },
        { "0300588569\t-001", "0300588569-001" },
    };

    public static TheoryData<string> NotIssuable => new()
    {
        "0300588568",       // wrong check digit
        "0300588569-000",   // suffix 000
        "030058856",        // 9 digits
        "03005885691",      // 11 digits
        "0300588569-01",    // 2-digit suffix
        "0300588569/001",   // wrong separator
        "0000000000",       // sum divisible by 11: never issued
        "1000000080",       // sum divisible by 11: never issued
        "1000000089",
        "０３００５８８５６９", // full-width digits
        "abcdefghij",
        "",
    };

    [Theory]
    [MemberData(nameof(Issuable))]
    public void IssuableTaxIdsAreAcceptedInCanonicalForm(string supplied, string canonical) =>
        Assert.Equal(canonical, TenantTaxIdRules.Issuable(supplied));

    [Theory]
    [MemberData(nameof(NotIssuable))]
    public void OtherValuesAreRejected(string supplied)
    {
        var error = Assert.Throws<ApplicationValidationException>(() => TenantTaxIdRules.Issuable(supplied));

        Assert.Equal("TENANT_TAX_ID_INVALID", error.Code);
    }
}
