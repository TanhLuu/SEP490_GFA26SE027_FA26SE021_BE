using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Queries;

// FN-016-01 View package, current term and upcoming renewal
public sealed class GetTenantSubscriptionTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    [Fact, UnitCase("FN-016-01", "UTCID03", "A", Pre = "Association admin of another association", Input = "This association's subscription id", Return = "No disclosure", Exception = "ForbiddenException")]
    public async Task FN016_01_UTCID03_OtherAssociationIsForbidden()
    {
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.TenantId = Guid.NewGuid();

        await Assert.ThrowsAsync<ForbiddenException>(() => new GetTenantSubscriptionQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions())
            .Handle(new(TestData.TenantId, _w.Store.Row!.Subscriptions[0].SubscriptionId), default));
    }
}
