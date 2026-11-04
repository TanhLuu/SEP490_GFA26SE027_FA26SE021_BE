using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantSites;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites;

// FN-014-01 Update permitted information and branding
public sealed class TenantSiteRulesTests
{

    [Fact, UnitCase("FN-014-01", "UTCID06", "N", Pre = "Valid stored state", Input = "Vietnamese display name",
        Return = "Stable DNS-compatible suggestion", Exception = "None")]
    public void FN014_01_UTCID06_RemovesVietnameseDiacritics()
    {
        Assert.Equal("hhdn-hoa-binh", TenantSiteRules.Slug("HHDN Hòa Bình"));
    }
}
