using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantLanding;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Queries;

// FN-011-02 View association public page content
public sealed class GetTenantLandingTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();

    [Fact, UnitCase("FN-011-02", "UTCID02", "N", Pre = "Tenant has no saved landing settings", Input = "Landing query",
        Return = "Platform defaults; no write", Exception = "None")]
    public async Task FN011_02_UTCID02_UsesPlatformDefaultsUntilFirstSave()
    {
        var result = await new GetTenantLandingQueryHandler(_store, _store, new TenantAccessPolicy(_actor)).Handle(new(TestData.TenantId), default);

        Assert.Same(_store.LandingDefaults, result);
        Assert.Equal(0, _store.Saves);
    }
}
