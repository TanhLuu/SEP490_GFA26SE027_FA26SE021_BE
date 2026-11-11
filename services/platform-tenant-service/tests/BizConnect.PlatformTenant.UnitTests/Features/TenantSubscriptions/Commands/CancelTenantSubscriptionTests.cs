using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.CancelTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands;

// FN-016-03 Reconcile, activate immediately or cancel a term based on conditions
public sealed class CancelTenantSubscriptionTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    private Task<SubscriptionResponse> Cancel(Guid id) =>
        new CancelTenantSubscriptionCommandHandler(_w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, id), default);

    [Fact, UnitCase("FN-016-03", "UTCID03", "N", Pre = "Unpaid renewal and matching immutable invoice request", Input = "Cancel purchase",
        Return = "Billing cancellation acknowledged; Platform cancellation committed", Exception = "None")]
    public async Task FN016_03_UTCID03_CancelsBillingBeforeCommittingUnpaidTerm()
    {
        var pending = _w.Store.Pending();

        var result = await Cancel(pending.SubscriptionId);

        Assert.Equal(TenantSubscriptionStatus.CANCELLED, result.Status);
        Assert.Equal(pending.SubscriptionId, Assert.Single(_w.Store.CancellationCalls).Source.SubscriptionId);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-016-03", "UTCID14", "A", Pre = "Future term has verified payment", Input = "Cancel purchase",
        Return = "Paid entitlement retained", Exception = "ConflictException")]
    public async Task FN016_03_UTCID14_VerifiedPaymentCannotBeCancelledAsUnpaid()
    {
        var pending = _w.Store.Pending(paid: true);

        await Assert.ThrowsAsync<ConflictException>(() => Cancel(pending.SubscriptionId));
        Assert.Empty(_w.Store.CancellationCalls);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-016-03", "UTCID15", "A", Pre = "Billing cannot void the invoice", Input = "Cancel unpaid purchase",
        Return = "Platform transaction rolled back", Exception = "ServiceUnavailableException")]
    public async Task FN016_03_UTCID15_BillingFailureRollsBackPlatformCancellation()
    {
        var pending = _w.Store.Pending();
        _w.Store.CancellationFailure = new ServiceUnavailableException("Billing offline");

        await Assert.ThrowsAsync<ServiceUnavailableException>(() => Cancel(pending.SubscriptionId));
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, _w.Store.Row!.Subscriptions.Single(s => s.SubscriptionId == pending.SubscriptionId).Status);
        Assert.Equal(0, _w.Store.Saves);
        Assert.Empty(_w.Store.CancelledInvoices);
    }
}
