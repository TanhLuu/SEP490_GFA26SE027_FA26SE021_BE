using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.Community.Queries.GetVotingCapability;

namespace BizConnect.PlatformTenant.UnitTests.Features.Community.Queries.GetVotingCapability;

/// <summary>
/// Verify operational voting entitlement against the association's purchased package.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetVotingCapabilityQueryHandlerTests
{
    private readonly FakeTenantStore _store = new();

    [Fact]
    public async Task ReturnsPurchasedOperationalCapability()
    {
        TestData.Grant(_store, "VOTING");

        var result = await new GetVotingCapabilityQueryHandler(_store, new TestClock(), new TenantOperationsActions(_store)).Handle(new(TestData.TenantId), default);

        Assert.True(result.IsEnabled);
        Assert.Equal(0, _store.Saves);
    }
}
