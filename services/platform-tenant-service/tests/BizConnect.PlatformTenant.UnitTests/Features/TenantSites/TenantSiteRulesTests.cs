using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantSites;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites;

// FN-014-01 Update permitted information and branding
public sealed class TenantSiteRulesTests
{

    [Fact, UnitCase("FN-014-01", "UTCID05", "N", Pre = "Subdomain suggestion from the association name", Input = "Display name 'HHDN Hòa Bình'",
        Return = "Suggestion 'hhdn-hoa-binh'", Exception = "None")]
    public void FN014_01_UTCID05_RemovesVietnameseDiacritics()
    {
        Assert.Equal("hhdn-hoa-binh", TenantSiteRules.Slug("HHDN Hòa Bình"));
    }
}
