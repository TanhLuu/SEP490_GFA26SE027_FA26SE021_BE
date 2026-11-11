using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ActivateTenantSubscriptionNow;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands;

// FN-016-03 Reconcile, activate immediately or cancel a term based on conditions
public sealed class ActivateTenantSubscriptionNowTests
{
    private readonly FakeSubscriptions _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    private TenantAccessPolicy Access() => new(_actor);

    private Task<SubscriptionResponse> Activate(Guid id, bool consent = true) =>
        new ActivateTenantSubscriptionNowCommandHandler(_store, _store, Access(), _clock).Handle(new(TestData.TenantId, id, new(consent)), default);

    [Fact, UnitCase("FN-016-03", "UTCID02", "N", Pre = "Verified future renewal exists", Input = "Activate now with time-loss consent",
        Return = "Old term ended by cancellation time; paid replacement starts now", Exception = "None")]
    public async Task FN016_03_UTCID02_AppliesPaidReplacementWithoutRewritingPurchasedPeriod()
    {
        var current = _store.Row!.Subscriptions[0];
        var end = current.EndsAt;
        var next = _store.Pending(paid: true);

        var result = await Activate(next.SubscriptionId);

        Assert.Equal((TenantSubscriptionStatus.ACTIVE, _clock.Now), (result.Status, result.StartsAt));
        Assert.Equal((TenantSubscriptionStatus.CANCELLED, end, _clock.Now), (current.Status, current.EndsAt, current.CancelledAt));
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-016-03", "UTCID12", "A", Pre = "Future term has no verified invoice", Input = "Activate now",
        Return = "Current term retained", Exception = "ConflictException")]
    public async Task FN016_03_UTCID12_UnpaidTermCannotReplaceCurrent()
    {
        var next = _store.Pending();

        await Assert.ThrowsAsync<ConflictException>(() => Activate(next.SubscriptionId));
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, _store.Row!.Subscriptions[0].Status);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-016-03", "UTCID13", "A", Pre = "Pending replacement term", Input = "Activate without consent",
        Return = "No write lock", Exception = "ApplicationValidationException")]
    public async Task FN016_03_UTCID13_MissingConsentDoesNotAcquireWriteLock()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Activate(Guid.NewGuid(), false));
        Assert.Equal(0, _store.Locks);
    }
}
