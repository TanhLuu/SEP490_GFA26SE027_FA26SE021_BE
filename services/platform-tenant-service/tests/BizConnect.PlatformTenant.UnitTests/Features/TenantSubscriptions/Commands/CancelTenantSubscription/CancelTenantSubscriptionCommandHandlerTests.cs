using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.CancelTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands.CancelTenantSubscription;

/// <summary>
/// Cancel billing before committing an unpaid cancellation. Roll back if billing fails.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CancelTenantSubscriptionCommandHandlerTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    private Task<SubscriptionResponse> Cancel(Guid id) =>
        new CancelTenantSubscriptionCommandHandler(_w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, id), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task CancelsBillingBeforeCommittingUnpaidTerm()
    {
        var pending = _w.Store.Pending();

        var result = await Cancel(pending.SubscriptionId);

        Assert.Equal(TenantSubscriptionStatus.CANCELLED, result.Status);
        Assert.Equal(pending.SubscriptionId, Assert.Single(_w.Store.CancellationCalls).Source.SubscriptionId);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task VerifiedPaymentCannotBeCancelledAsUnpaid()
    {
        var pending = _w.Store.Pending(paid: true);

        await Assert.ThrowsAsync<ConflictException>(() => Cancel(pending.SubscriptionId));
        Assert.Empty(_w.Store.CancellationCalls);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task BillingFailureRollsBackPlatformCancellation()
    {
        var pending = _w.Store.Pending();
        _w.Store.CancellationFailure = new ServiceUnavailableException("Billing offline");

        await Assert.ThrowsAsync<ServiceUnavailableException>(() => Cancel(pending.SubscriptionId));
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, _w.Store.Row!.Subscriptions.Single(s => s.SubscriptionId == pending.SubscriptionId).Status);
        Assert.Equal(0, _w.Store.Saves);
        Assert.Empty(_w.Store.CancelledInvoices);
    }
}
