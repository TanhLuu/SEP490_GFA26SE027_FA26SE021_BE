using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetCurrentTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Queries.GetCurrentTenantSubscription;

/// <summary>
/// Overlapping active terms must be reported instead of silently selecting a subscription.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetCurrentTenantSubscriptionQueryHandlerTests
{
    private readonly FakeSubscriptions _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    private TenantAccessPolicy Access() => new(_actor);

    [Trait("Type", "A")]
    [Fact]
    public async Task OverlappingActiveTermsFailVisibly()
    {
        TestData.Term(_store.Row!);

        await Assert.ThrowsAsync<ConflictException>(() => new GetCurrentTenantSubscriptionQueryHandler(_store, Access(), _clock).Handle(new(TestData.TenantId), default));
        Assert.Equal(0, _store.Saves);
    }
}
