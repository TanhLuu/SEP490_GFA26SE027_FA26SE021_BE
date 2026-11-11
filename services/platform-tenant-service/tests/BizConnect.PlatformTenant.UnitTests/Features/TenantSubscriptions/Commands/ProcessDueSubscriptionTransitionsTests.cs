using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ProcessDueSubscriptionTransitions;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands;

// FN-016-03 Reconcile, activate immediately or cancel a term based on conditions
public sealed class ProcessDueSubscriptionTransitionsTests
{
    private readonly FakeSubscriptions _store = new();
    private readonly FakeAiAdministration _usage = new();
    private readonly TestClock _clock = new();
    private TenantSubscriptionsActions Actions() => new(_store, _store, _store, _store, _store, _usage);

    private Task<int> Process() =>
        new ProcessDueSubscriptionTransitionsCommandHandler(_store, _store, _store, _store, _clock, Actions()).Handle(new(100), default);

    [Fact, UnitCase("FN-016-03", "UTCID04", "N", Pre = "Current term ends now and next scheduled term is verified", Input = "Maintenance tick",
        Return = "Two transitions applied without overlap", Exception = "None")]
    public async Task FN016_03_UTCID04_ExpiresOldAndActivatesVerifiedScheduledTerm()
    {
        _store.Row!.Subscriptions[0].EndsAt = _clock.Now;
        var next = _store.Pending(paid: true);

        var result = await Process();

        Assert.Equal(2, result);
        Assert.Equal(TenantSubscriptionStatus.EXPIRED, _store.Row.Subscriptions[0].Status);
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, next.Status);
    }

    [Fact, UnitCase("FN-016-03", "UTCID05", "N", Pre = "Unpaid purchase past immutable payment deadline", Input = "Maintenance tick",
        Return = "Billing and Platform cancellation applied", Exception = "None")]
    public async Task FN016_03_UTCID05_OverdueUnpaidPurchaseIsVoided()
    {
        var pending = _store.Pending();
        pending.CreatedAt = _clock.Now.AddDays(-2);
        _store.Outbox.Clear();
        _store.Outbox.Add(SubscriptionInvoiceRequest.Create(pending, pending.PlanVersion, pending.CreatedAt));

        Assert.Equal(1, await Process());
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, pending.Status);
        Assert.Single(_store.CancelledInvoices);
    }

    [Fact, UnitCase("FN-016-03", "UTCID16", "A", Pre = "Expired unpaid purchase; Billing unavailable", Input = "Maintenance tick",
        Return = "Unpaid term retained for next sweep", Exception = "None")]
    public async Task FN016_03_UTCID16_UnavailableBillingLeavesOverduePurchaseForRetry()
    {
        var pending = _store.Pending();
        pending.CreatedAt = _clock.Now.AddDays(-2);
        _store.Outbox.Clear();
        _store.Outbox.Add(SubscriptionInvoiceRequest.Create(pending, pending.PlanVersion, pending.CreatedAt));
        _store.CancellationFailure = new ServiceUnavailableException("Billing offline");

        Assert.Equal(0, await Process());
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, _store.Row!.Subscriptions.Single(s => s.SubscriptionId == pending.SubscriptionId).Status);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-016-03", "UTCID22", "B", Pre = "Unpaid purchase requested 1 hour ago (2-hour deadline)", Input = "Maintenance tick",
        Return = "Purchase kept until its deadline", Exception = "None")]
    public async Task FN016_03_UTCID22_PurchaseWithinTwoHourDeadlineIsKept()
    {
        var pending = _store.Pending();
        pending.CreatedAt = _clock.Now.AddHours(-1);
        _store.Outbox.Clear();
        _store.Outbox.Add(SubscriptionInvoiceRequest.Create(pending, pending.PlanVersion, pending.CreatedAt));

        Assert.Equal(0, await Process());
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, pending.Status);
    }

    [Fact, UnitCase("FN-016-03", "UTCID23", "B", Pre = "Unpaid purchase requested 3 hours ago (2-hour deadline)", Input = "Maintenance tick",
        Return = "Purchase cancelled through Billing", Exception = "None")]
    public async Task FN016_03_UTCID23_PurchasePastTwoHourDeadlineIsCancelled()
    {
        var pending = _store.Pending();
        pending.CreatedAt = _clock.Now.AddHours(-3);
        _store.Outbox.Clear();
        _store.Outbox.Add(SubscriptionInvoiceRequest.Create(pending, pending.PlanVersion, pending.CreatedAt));

        Assert.Equal(1, await Process());
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, pending.Status);
    }
}
