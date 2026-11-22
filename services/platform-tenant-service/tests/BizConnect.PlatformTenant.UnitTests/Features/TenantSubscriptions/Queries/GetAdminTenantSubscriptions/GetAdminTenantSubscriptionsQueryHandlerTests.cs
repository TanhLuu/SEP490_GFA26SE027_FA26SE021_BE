using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetAdminTenantSubscriptions;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Queries.GetAdminTenantSubscriptions;

public sealed class GetAdminTenantSubscriptionsQueryHandlerTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    [Fact]
    public async Task RejectsOversizedPage()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => new GetAdminTenantSubscriptionsQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, 1, 101), default));
        Assert.Equal(0, _w.Store.Reads);
    }
}
