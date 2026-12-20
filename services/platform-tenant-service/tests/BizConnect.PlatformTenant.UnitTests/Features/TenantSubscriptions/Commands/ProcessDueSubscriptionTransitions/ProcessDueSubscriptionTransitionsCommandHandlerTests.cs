using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ProcessDueSubscriptionTransitions;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands.ProcessDueSubscriptionTransitions;

/// <summary>
/// Activate verified scheduled terms and void overdue unpaid purchases only after billing is checked.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ProcessDueSubscriptionTransitionsCommandHandlerTests
{
    private readonly FakeSubscriptions _store = new();
    private readonly FakeAiAdministration _usage = new();
    private readonly TestClock _clock = new();
    private TenantSubscriptionsActions Actions() => new(_store, _store, _store, _store, _store, _usage);

    private Task<int> Process() =>
        new ProcessDueSubscriptionTransitionsCommandHandler(_store, _store, _store, _store, _clock, Actions()).Handle(new(100), default);

    [Fact]
    public async Task ExpiresOldAndActivatesVerifiedScheduledTerm()
    {
        _store.Row!.Subscriptions[0].EndsAt = _clock.Now;
        var next = _store.Pending(paid: true);

        var result = await Process();

        Assert.Equal(2, result);
        Assert.Equal(TenantSubscriptionStatus.EXPIRED, _store.Row.Subscriptions[0].Status);
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, next.Status);
    }

    [Fact]
    public async Task OverdueUnpaidPurchaseIsVoided()
    {
        var pending = _store.Pending();
        pending.CreatedAt = _clock.Now.AddDays(-2);
        _store.Outbox.Clear();
        _store.Outbox.Add(SubscriptionInvoiceRequest.Create(pending, pending.PlanVersion, pending.CreatedAt));

        Assert.Equal(1, await Process());
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, pending.Status);
        Assert.Single(_store.CancelledInvoices);
    }

    [Fact]
    public async Task UnavailableBillingLeavesOverduePurchaseForRetry()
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

    [Fact]
    public async Task PurchaseWithinTwoHourDeadlineIsKept()
    {
        var pending = _store.Pending();
        pending.CreatedAt = _clock.Now.AddHours(-1);
        _store.Outbox.Clear();
        _store.Outbox.Add(SubscriptionInvoiceRequest.Create(pending, pending.PlanVersion, pending.CreatedAt));

        Assert.Equal(0, await Process());
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, pending.Status);
    }

    [Fact]
    public async Task PurchasePastTwoHourDeadlineIsCancelled()
    {
        var pending = _store.Pending();
        pending.CreatedAt = _clock.Now.AddHours(-3);
        _store.Outbox.Clear();
        _store.Outbox.Add(SubscriptionInvoiceRequest.Create(pending, pending.PlanVersion, pending.CreatedAt));

        Assert.Equal(1, await Process());
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, pending.Status);
    }
}
