using BizConnect.PlatformTenant.Application.Features.Tenants.Queries.SearchFinanceTenants;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.Tenants.Queries.SearchFinanceTenants;

public sealed class SearchFinanceTenantsQueryHandlerTests
{
    private readonly FakeTenantReadStore _store = new();

    [Fact]
    public async Task SearchesMatchingTenants()
    {
        var handler = new SearchFinanceTenantsQueryHandler(_store);
        var res = await handler.Handle(new("Hoa Binh"), default);
        Assert.NotNull(res);
        Assert.Single(res);
        Assert.Equal(TestData.TenantId, res[0]);
    }

    [Fact]
    public async Task SearchNonExistentReturnsEmpty()
    {
        var handler = new SearchFinanceTenantsQueryHandler(_store);
        var res = await handler.Handle(new("NONEXISTENT"), default);
        Assert.NotNull(res);
        Assert.Empty(res);
    }
}
