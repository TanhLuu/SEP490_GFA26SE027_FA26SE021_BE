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

    [Fact, UnitCase("FN-016-01", "UTCID07", "N", Pre = "Valid stored state", Input = "Own subscription id",
        Return = "Verified operational subscription DTO", Exception = "None")]
    public async Task FN016_01_UTCID07_ReturnsOwnedTermWithVerifiedPayment()
    {
        var term = _w.Store.Row!.Subscriptions[0];

        var result = await new GetTenantSubscriptionQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, term.SubscriptionId), default);

        Assert.Equal(term.SubscriptionId, result.SubscriptionId);
        Assert.True(result.PaymentVerified);
        Assert.True(result.TenantOperational);
    }

    [Fact, UnitCase("FN-016-01", "UTCID08", "A", Pre = "Valid stored state", Input = "Subscription not owned by this tenant",
        Return = "No disclosure or writes", Exception = "NotFoundException")]
    public async Task FN016_01_UTCID08_UnknownSubscriptionIsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => new GetTenantSubscriptionQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, Guid.NewGuid()), default));
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-016-01", "UTCID11", "A", Pre = "Association admin of another association", Input = "This association's subscription id", Return = "No disclosure", Exception = "ForbiddenException")]
    public async Task FN016_01_UTCID11_OtherAssociationIsForbidden()
    {
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.TenantId = Guid.NewGuid();

        await Assert.ThrowsAsync<ForbiddenException>(() => new GetTenantSubscriptionQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions())
            .Handle(new(TestData.TenantId, _w.Store.Row!.Subscriptions[0].SubscriptionId), default));
    }
}
