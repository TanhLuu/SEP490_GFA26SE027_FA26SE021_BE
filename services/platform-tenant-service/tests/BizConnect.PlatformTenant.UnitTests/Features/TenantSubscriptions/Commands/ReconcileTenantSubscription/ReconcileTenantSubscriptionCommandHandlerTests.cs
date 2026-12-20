using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ReconcileTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands.ReconcileTenantSubscription;

/// <summary>
/// Only the authorized association can trigger reconciliation before reading its subscription.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ReconcileTenantSubscriptionCommandHandlerTests
{
    private readonly FakeSubscriptions _store = new();
    private readonly FakeAiAdministration _usage = new();
    private readonly FakeIntegrationTransport _sync = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    private TenantAccessPolicy Access() => new(_actor);
    private TenantSubscriptionsActions Actions() => new(_store, _store, _store, _store, _store, _usage);

    [Trait("Type", "N")]
    [Fact]
    public async Task SynchronizesBeforeReadingSubscription()
    {
        var pending = _store.Pending();

        var result = await new ReconcileTenantSubscriptionCommandHandler(_store, Access(), _clock, Actions(), _sync).Handle(new(TestData.TenantId, pending.SubscriptionId), default);

        Assert.Equal(pending.SubscriptionId, result.SubscriptionId);
        Assert.Equal((TestData.TenantId, pending.SubscriptionId, (Guid? )null), Assert.Single(_sync.Synchronizations));
        Assert.Equal(0, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task WrongTenantCannotTriggerSynchronization()
    {
        _actor.IsSuperAdmin = false;
        _actor.TenantId = Guid.NewGuid();
        _actor.Granted.Add(TenantPermissions.SubscriptionManage);

        await Assert.ThrowsAsync<ForbiddenException>(() => new ReconcileTenantSubscriptionCommandHandler(_store, Access(), _clock, Actions(), _sync).Handle(new(TestData.TenantId, Guid.NewGuid()), default));
        Assert.Empty(_sync.Synchronizations);
    }
}
