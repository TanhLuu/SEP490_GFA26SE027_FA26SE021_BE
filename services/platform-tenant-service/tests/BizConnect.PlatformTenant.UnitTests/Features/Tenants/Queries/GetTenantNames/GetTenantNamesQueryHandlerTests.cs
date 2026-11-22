using BizConnect.PlatformTenant.Application.Features.Tenants.Queries.GetTenantNames;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.Tenants.Queries.GetTenantNames;

public sealed class GetTenantNamesQueryHandlerTests
{
    private readonly FakeTenantReadStore _store = new();

    [Fact]
    public async Task ReturnsNamesForRequestedTenants()
    {
        var handler = new GetTenantNamesQueryHandler(_store);
        var res = await handler.Handle(new([TestData.TenantId]), default);
        Assert.NotNull(res);
        Assert.Single(res);
        Assert.Equal(TestData.TenantId, res[0].TenantId);
    }

    [Fact]
    public async Task ReturnsEmptyForNonExistentTenants()
    {
        var handler = new GetTenantNamesQueryHandler(_store);
        var res = await handler.Handle(new([Guid.NewGuid()]), default);
        Assert.NotNull(res);
        Assert.Empty(res);
    }
}
