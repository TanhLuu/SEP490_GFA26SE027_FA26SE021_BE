using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetAdminTenantSubscriptions;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Queries;

// FN-016-01 View package, current term and upcoming renewal
public sealed class GetAdminTenantSubscriptionsTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    [Fact, UnitCase("FN-016-01", "UTCID04", "B", Pre = "Subscription page size is 1–100", Input = "SA lists subscriptions with page size 101",
        Return = "No page query", Exception = "ApplicationValidationException")]
    public async Task FN016_01_UTCID04_RejectsOversizedPage()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => new GetAdminTenantSubscriptionsQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, 1, 101), default));
        Assert.Equal(0, _w.Store.Reads);
    }
}
