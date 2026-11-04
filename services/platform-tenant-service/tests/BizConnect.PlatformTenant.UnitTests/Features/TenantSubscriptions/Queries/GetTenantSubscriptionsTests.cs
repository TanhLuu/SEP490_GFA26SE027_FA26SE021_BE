using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetTenantSubscriptions;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Queries;

// FN-016-01 View plan, current term and upcoming renewal
public sealed class GetTenantSubscriptionsTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    [Fact, UnitCase("FN-016-01", "UTCID09", "N", Pre = "Valid stored state", Input = "Tenant, page 1, size 10",
        Return = "Mapped tenant subscription page", Exception = "None")]
    public async Task FN016_01_UTCID09_ReturnsTenantScopedSubscriptionPage()
    {
        var result = await new GetTenantSubscriptionsQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, 1, 10), default);

        Assert.Equal(_w.Store.Row!.Subscriptions[0].SubscriptionId, Assert.Single(result.Items).SubscriptionId);
        Assert.Equal((1, 1), (result.TotalCount, result.TotalPages));
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-016-01", "UTCID10", "B", Pre = "Valid stored state", Input = "Page size 101",
        Return = "No page query", Exception = "ApplicationValidationException")]
    public async Task FN016_01_UTCID10_RejectsOversizedPage()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => new GetTenantSubscriptionsQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, 1, 101), default));
        Assert.Equal(0, _w.Store.Reads);
    }
}
