using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.Tenants.Queries.GetTenant;

namespace BizConnect.PlatformTenant.UnitTests.Features.Tenants.Queries;

// FN-013-01 Look up associations and operational status
public sealed class GetTenantTests
{
    private readonly FakeTenantReadStore _store = new();

    [Fact, UnitCase("FN-013-01", "UTCID07", "N", Pre = "Valid stored state", Input = "Existing tenant id",
        Return = "Detail DTO includes current subscription", Exception = "None")]
    public async Task FN013_01_UTCID07_ReturnsDetailAndCurrentTerm()
    {
        var tenant = _store.Tenants[0];
        var term = TestData.Term(tenant);

        var result = await new GetTenantQueryHandler(_store, new TestClock()).Handle(new(tenant.TenantId), default);

        Assert.Equal(tenant.LegalName, result.LegalName);
        Assert.Equal(term.SubscriptionId, result.CurrentSubscription!.SubscriptionId);
        Assert.Equal(1, _store.Reads);
    }
}
