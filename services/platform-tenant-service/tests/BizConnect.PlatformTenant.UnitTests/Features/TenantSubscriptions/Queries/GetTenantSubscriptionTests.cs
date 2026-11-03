using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Queries;

// FN-016-01 View plan, current term and upcoming renewal
public sealed class GetTenantSubscriptionTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    [Fact, UnitCase("FN-016-01", "UTCID06", "N", Pre = "Valid stored state", Input = "Own subscription id",
        Return = "Verified operational subscription DTO", Exception = "None")]
    public async Task FN016_01_UTCID06_ReturnsOwnedTermWithVerifiedPayment()
    {
        var term = _w.Store.Row!.Subscriptions[0];

        var result = await new GetTenantSubscriptionQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, term.SubscriptionId), default);

        Assert.Equal(term.SubscriptionId, result.SubscriptionId);
        Assert.True(result.PaymentVerified);
        Assert.True(result.TenantOperational);
    }
}
