using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.RenewTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands;

// FN-016-02 Purchase renewal or change plan
public sealed class RenewTenantSubscriptionTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    private Task<SubscriptionChangeResponse> Renew(Guid? expectedVersion = null) =>
        new RenewTenantSubscriptionCommandHandler(_w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, new(expectedVersion ?? _w.Store.Target.PlanVersionId, _w.Store.Row!.Subscriptions[0].SubscriptionId)), default);

    [Fact, UnitCase("FN-016-02", "UTCID04", "N", Pre = "Valid stored state", Input = "Expected latest plan and current subscription ids",
        Return = "Future unpaid term and one invoice event", Exception = "None")]
    public async Task FN016_02_UTCID04_CreatesUnpaidRenewalAfterCurrentTerm()
    {
        var end = _w.Store.Row!.Subscriptions[0].EndsAt;

        var result = await Renew();

        Assert.Equal((SubscriptionOperation.RENEW, TenantSubscriptionStatus.PENDING_PAYMENT, end), (result.Subscription.Operation, result.Subscription.Status, result.Subscription.StartsAt));
        Assert.False(result.Subscription.ActivatesImmediatelyOnPayment);
        Assert.Single(_w.Store.Outbox);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-016-02", "UTCID05", "A", Pre = "An unpaid purchase already exists", Input = "Another renewal",
        Return = "No second term or invoice", Exception = "ConflictException")]
    public async Task FN016_02_UTCID05_ExistingPendingPurchaseBlocksDuplicateInvoice()
    {
        await Renew();

        await Assert.ThrowsAsync<ConflictException>(() => Renew());
        Assert.Single(_w.Store.Row!.Subscriptions, s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT);
        Assert.Single(_w.Store.Outbox);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-016-02", "UTCID06", "A", Pre = "Preview plan id differs from latest selectable version", Input = "Renewal with stale expected id",
        Return = "No purchase", Exception = "ConflictException")]
    public async Task FN016_02_UTCID06_StalePreviewCannotBuyDifferentPrice()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Renew(Guid.NewGuid()));
        Assert.Empty(_w.Store.Added);
        Assert.Equal(0, _w.Store.Saves);
    }
}
