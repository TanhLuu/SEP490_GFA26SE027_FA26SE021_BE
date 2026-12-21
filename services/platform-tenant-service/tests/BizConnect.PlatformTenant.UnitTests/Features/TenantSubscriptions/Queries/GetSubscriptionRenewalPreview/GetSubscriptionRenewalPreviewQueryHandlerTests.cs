using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetSubscriptionRenewalPreview;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Queries.GetSubscriptionRenewalPreview;

/// <summary>
/// Preview the latest selectable renewal without changing the current term.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetSubscriptionRenewalPreviewQueryHandlerTests
{
    private readonly FakeSubscriptions _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    private TenantAccessPolicy Access() => new(_actor);

    [Trait("Type", "N")]
    [Fact]
    public async Task ShowsLatestSelectableRenewalWithoutChangingCurrentTerm()
    {
        var current = _store.Row!.Subscriptions[0];

        var result = await new GetSubscriptionRenewalPreviewQueryHandler(_store, _store, Access(), _clock).Handle(new(TestData.TenantId), default);

        Assert.Equal((current.SubscriptionId, _store.Target.PlanVersionId, current.EndsAt), (result.SubscriptionId, result.RenewalConfiguration.PlanVersionId, result.StartsAt));
        Assert.True(result.PriceChanged);
        Assert.Equal(0, _store.Saves);
    }
}
