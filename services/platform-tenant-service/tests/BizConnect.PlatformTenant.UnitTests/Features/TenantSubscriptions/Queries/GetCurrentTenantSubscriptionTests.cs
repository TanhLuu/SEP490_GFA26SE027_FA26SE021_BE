using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetCurrentTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Queries;

// FN-016-01 View plan, current term and upcoming renewal
public sealed class GetCurrentTenantSubscriptionTests
{
    private readonly FakeSubscriptions _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    private TenantAccessPolicy Access() => new(_actor);

    [Fact, UnitCase("FN-016-01", "UTCID03", "N", Pre = "Valid stored state", Input = "Current subscription query",
        Return = "One effective ACTIVE term", Exception = "None")]
    public async Task FN016_01_UTCID03_ReturnsCurrentEffectiveTerm()
    {
        var result = await new GetCurrentTenantSubscriptionQueryHandler(_store, Access(), _clock).Handle(new(TestData.TenantId), default);

        Assert.Equal(_store.Row!.Subscriptions[0].SubscriptionId, result.SubscriptionId);
        Assert.True(result.TenantOperational);
    }

    [Fact, UnitCase("FN-016-01", "UTCID04", "A", Pre = "Corrupt persisted data contains overlapping ACTIVE terms", Input = "Current term query",
        Return = "No arbitrary term selected", Exception = "ConflictException")]
    public async Task FN016_01_UTCID04_OverlappingActiveTermsFailVisibly()
    {
        TestData.Term(_store.Row!);

        await Assert.ThrowsAsync<ConflictException>(() => new GetCurrentTenantSubscriptionQueryHandler(_store, Access(), _clock).Handle(new(TestData.TenantId), default));
        Assert.Equal(0, _store.Saves);
    }
}
