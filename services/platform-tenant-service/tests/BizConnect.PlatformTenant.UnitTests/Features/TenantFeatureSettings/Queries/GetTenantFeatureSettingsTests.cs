using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Queries.GetTenantFeatureSettings;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantFeatureSettings.Queries;

// FN-017-02 Configure association features
public sealed class GetTenantFeatureSettingsTests
{
    private readonly TenantOperationsWorld _w = new();

    [Fact, UnitCase("FN-017-02", "UTCID06", "N", Pre = "Valid stored state", Input = "Feature settings query",
        Return = "Current settings without writes", Exception = "None")]
    public async Task FN017_02_UTCID06_ReturnsOperationalFeatureSettings()
    {
        TestData.Grant(_w.Store, "VOTING");

        var result = await new GetTenantFeatureSettingsQueryHandler(_w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId), default);

        Assert.True(Assert.Single(result.Features).OperationalEnabled);
        Assert.Equal(0, _w.Store.Saves);
    }
}
