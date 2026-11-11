using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ReconcileTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands;

// FN-016-03 Reconcile, activate immediately or cancel a term based on conditions
public sealed class ReconcileTenantSubscriptionTests
{
    private readonly FakeSubscriptions _store = new();
    private readonly FakeAiAdministration _usage = new();
    private readonly FakeIntegrationTransport _sync = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    private TenantAccessPolicy Access() => new(_actor);
    private TenantSubscriptionsActions Actions() => new(_store, _store, _store, _store, _store, _usage);

    [Fact, UnitCase("FN-016-03", "UTCID06", "N", Pre = "Pending platform subscription", Input = "Existing tenant subscription",
        Return = "Authoritative synchronization then mapped result", Exception = "None")]
    public async Task FN016_03_UTCID06_SynchronizesBeforeReadingSubscription()
    {
        var pending = _store.Pending();

        var result = await new ReconcileTenantSubscriptionCommandHandler(_store, Access(), _clock, Actions(), _sync).Handle(new(TestData.TenantId, pending.SubscriptionId), default);

        Assert.Equal(pending.SubscriptionId, result.SubscriptionId);
        Assert.Equal((TestData.TenantId, pending.SubscriptionId, (Guid? )null), Assert.Single(_sync.Synchronizations));
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-016-03", "UTCID17", "A", Pre = "Caller belongs to another tenant", Input = "Reconcile subscription",
        Return = "No synchronization call", Exception = "ForbiddenException")]
    public async Task FN016_03_UTCID17_WrongTenantCannotTriggerSynchronization()
    {
        _actor.IsSuperAdmin = false;
        _actor.TenantId = Guid.NewGuid();
        _actor.Granted.Add(TenantPermissions.SubscriptionManage);

        await Assert.ThrowsAsync<ForbiddenException>(() => new ReconcileTenantSubscriptionCommandHandler(_store, Access(), _clock, Actions(), _sync).Handle(new(TestData.TenantId, Guid.NewGuid()), default));
        Assert.Empty(_sync.Synchronizations);
    }
}
