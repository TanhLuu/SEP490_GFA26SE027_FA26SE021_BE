using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.Tenants.Queries.GetTenant;

namespace BizConnect.PlatformTenant.UnitTests.Features.Tenants.Queries.GetTenant;

public sealed class GetTenantQueryHandlerTests
{
    private readonly FakeTenantReadStore _store = new();

    [Fact]
    public async Task ReturnsDetailAndCurrentTerm()
    {
        var tenant = _store.Tenants[0];
        var term = TestData.Term(tenant);

        var result = await new GetTenantQueryHandler(_store, new TestClock()).Handle(new(tenant.TenantId), default);

        Assert.Equal(tenant.LegalName, result.LegalName);
        Assert.Equal(term.SubscriptionId, result.CurrentSubscription!.SubscriptionId);
        Assert.Equal(1, _store.Reads);
    }
}
