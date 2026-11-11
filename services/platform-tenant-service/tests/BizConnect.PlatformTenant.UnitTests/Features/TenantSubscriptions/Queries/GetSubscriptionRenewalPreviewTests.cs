using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetSubscriptionRenewalPreview;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Queries;

// FN-016-01 View package, current term and upcoming renewal
public sealed class GetSubscriptionRenewalPreviewTests
{
    private readonly FakeSubscriptions _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    private TenantAccessPolicy Access() => new(_actor);

    [Fact, UnitCase("FN-016-01", "UTCID01", "N", Pre = "Paid current term; newer price version is selectable", Input = "Renewal preview",
        Return = "New configuration shown; no purchase", Exception = "None")]
    public async Task FN016_01_UTCID01_ShowsLatestSelectableRenewalWithoutChangingCurrentTerm()
    {
        var current = _store.Row!.Subscriptions[0];

        var result = await new GetSubscriptionRenewalPreviewQueryHandler(_store, _store, Access(), _clock).Handle(new(TestData.TenantId), default);

        Assert.Equal((current.SubscriptionId, _store.Target.PlanVersionId, current.EndsAt), (result.SubscriptionId, result.RenewalConfiguration.PlanVersionId, result.StartsAt));
        Assert.True(result.PriceChanged);
        Assert.Equal(0, _store.Saves);
    }

}
