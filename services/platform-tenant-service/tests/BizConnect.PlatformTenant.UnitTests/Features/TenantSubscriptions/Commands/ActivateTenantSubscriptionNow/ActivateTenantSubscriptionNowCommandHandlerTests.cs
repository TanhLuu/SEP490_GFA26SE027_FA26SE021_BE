using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ActivateTenantSubscriptionNow;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands.ActivateTenantSubscriptionNow;

/// <summary>
/// Require consent and verified payment before replacing the active term. Preserve the purchased period.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ActivateTenantSubscriptionNowCommandHandlerTests
{
    private readonly FakeSubscriptions _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    private TenantAccessPolicy Access() => new(_actor);

    private Task<SubscriptionResponse> Activate(Guid id, bool consent = true) =>
        new ActivateTenantSubscriptionNowCommandHandler(_store, _store, Access(), _clock).Handle(new(TestData.TenantId, id, new(consent)), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task AppliesPaidReplacementWithoutRewritingPurchasedPeriod()
    {
        var current = _store.Row!.Subscriptions[0];
        var end = current.EndsAt;
        var next = _store.Pending(paid: true);

        var result = await Activate(next.SubscriptionId);

        Assert.Equal((TenantSubscriptionStatus.ACTIVE, _clock.Now), (result.Status, result.StartsAt));
        Assert.Equal((TenantSubscriptionStatus.CANCELLED, end, _clock.Now), (current.Status, current.EndsAt, current.CancelledAt));
        Assert.Equal(1, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task UnpaidTermCannotReplaceCurrent()
    {
        var next = _store.Pending();

        await Assert.ThrowsAsync<ConflictException>(() => Activate(next.SubscriptionId));
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, _store.Row!.Subscriptions[0].Status);
        Assert.Equal(0, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task MissingConsentDoesNotAcquireWriteLock()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Activate(Guid.NewGuid(), false));
        Assert.Equal(0, _store.Locks);
    }
}
