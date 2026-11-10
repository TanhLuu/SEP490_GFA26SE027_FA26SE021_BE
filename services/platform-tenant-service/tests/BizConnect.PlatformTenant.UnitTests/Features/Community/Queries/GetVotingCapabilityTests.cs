using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.Community.Queries.GetVotingCapability;

namespace BizConnect.PlatformTenant.UnitTests.Features.Community.Queries;

// FN-017-01 View features, quotas and usage
public sealed class GetVotingCapabilityTests
{
    private readonly FakeTenantStore _store = new();

    [Fact, UnitCase("FN-017-01", "UTCID01", "N", Pre = "Paid active snapshot includes VOTING", Input = "Tenant capability query",
        Return = "Purchased active feature enabled", Exception = "None")]
    public async Task FN017_01_UTCID01_ReturnsPurchasedOperationalCapability()
    {
        TestData.Grant(_store, "VOTING");

        var result = await new GetVotingCapabilityQueryHandler(_store, new TestClock(), new TenantOperationsActions(_store)).Handle(new(TestData.TenantId), default);

        Assert.True(result.IsEnabled);
        Assert.Equal(0, _store.Saves);
    }
}
