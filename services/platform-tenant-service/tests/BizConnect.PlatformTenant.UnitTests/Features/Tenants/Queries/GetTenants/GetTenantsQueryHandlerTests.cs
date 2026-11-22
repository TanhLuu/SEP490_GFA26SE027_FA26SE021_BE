using BizConnect.PlatformTenant.Application.Features.Tenants.Queries.GetTenants;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.Tenants.Queries.GetTenants;

public sealed class GetTenantsQueryHandlerTests
{
    private readonly FakeTenantReadStore _store = new();
    private readonly TestClock _clock = new();

    [Fact]
    public async Task ReturnsPagedTenants()
    {
        var handler = new GetTenantsQueryHandler(_store, _clock);
        var res = await handler.Handle(new(null, 1, 10), default);
        Assert.NotNull(res);
        Assert.Single(res.Items);
    }

    [Fact]
    public async Task FilterByStatusReturnsMatchingTenants()
    {
        var handler = new GetTenantsQueryHandler(_store, _clock);
        var res = await handler.Handle(new(TenantStatus.ACTIVE, 1, 10), default);
        Assert.NotNull(res);
        Assert.All(res.Items, t => Assert.Equal(TenantStatus.ACTIVE, t.Status));
    }
}
