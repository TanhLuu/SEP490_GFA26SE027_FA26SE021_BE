using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ActivateTenantSubscriptionNow;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands;

// FN-016-03 Reconcile, activate immediately or cancel a term
public sealed class ActivateTenantSubscriptionNowTests
{
    private readonly FakeSubscriptions _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    private TenantAccessPolicy Access() => new(_actor);

    private Task<SubscriptionResponse> Activate(Guid id, bool consent = true) =>
        new ActivateTenantSubscriptionNowCommandHandler(_store, _store, Access(), _clock).Handle(new(TestData.TenantId, id, new(consent)), default);

    [Fact, UnitCase("FN-016-03", "UTCID04", "N", Pre = "Verified future renewal exists", Input = "Activate now with time-loss consent",
        Return = "Old term ended by cancellation time; paid replacement starts now", Exception = "None")]
    public async Task FN016_03_UTCID04_AppliesPaidReplacementWithoutRewritingPurchasedPeriod()
    {
        var current = _store.Row!.Subscriptions[0];
        var end = current.EndsAt;
        var next = _store.Pending(paid: true);

        var result = await Activate(next.SubscriptionId);

        Assert.Equal((TenantSubscriptionStatus.ACTIVE, _clock.Now), (result.Status, result.StartsAt));
        Assert.Equal((TenantSubscriptionStatus.CANCELLED, end, _clock.Now), (current.Status, current.EndsAt, current.CancelledAt));
        Assert.Equal(1, _store.Saves);
    }
}
