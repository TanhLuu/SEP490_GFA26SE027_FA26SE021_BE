using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantLanding;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Queries.GetTenantLanding;

public sealed class GetTenantLandingQueryHandlerTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();

    [Fact]
    public async Task UsesPlatformDefaultsUntilFirstSave()
    {
        var result = await new GetTenantLandingQueryHandler(_store, _store, new TenantAccessPolicy(_actor)).Handle(new(TestData.TenantId), default);

        Assert.Same(_store.LandingDefaults, result);
        Assert.Equal(0, _store.Saves);
    }
}
