using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ProcessDueSubscriptionTransitions;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands;

// FN-016-03 Reconcile, activate immediately or cancel a term
public sealed class ProcessDueSubscriptionTransitionsTests
{
    private readonly FakeSubscriptions _store = new();
    private readonly FakeAiAdministration _usage = new();
    private readonly TestClock _clock = new();
    private TenantSubscriptionsActions Actions() => new(_store, _store, _store, _store, _store, _usage);

    private Task<int> Process() =>
        new ProcessDueSubscriptionTransitionsCommandHandler(_store, _store, _store, _store, _clock, Actions()).Handle(new(100), default);

    [Fact, UnitCase("FN-016-03", "UTCID06", "N", Pre = "Current term ends now and next scheduled term is verified", Input = "Maintenance tick",
        Return = "Two transitions applied without overlap", Exception = "None")]
    public async Task FN016_03_UTCID06_ExpiresOldAndActivatesVerifiedScheduledTerm()
    {
        _store.Row!.Subscriptions[0].EndsAt = _clock.Now;
        var next = _store.Pending(paid: true);

        var result = await Process();

        Assert.Equal(2, result);
        Assert.Equal(TenantSubscriptionStatus.EXPIRED, _store.Row.Subscriptions[0].Status);
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, next.Status);
    }
}
