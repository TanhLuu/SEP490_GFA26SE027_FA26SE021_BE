using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Queries.GetTenantSubscription;

/// <summary>
/// Reject subscription reads from a different association.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetTenantSubscriptionQueryHandlerTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    [Trait("Type", "A")]
    [Fact]
    public async Task OtherAssociationIsForbidden()
    {
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.TenantId = Guid.NewGuid();

        await Assert.ThrowsAsync<ForbiddenException>(() => new GetTenantSubscriptionQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions())
            .Handle(new(TestData.TenantId, _w.Store.Row!.Subscriptions[0].SubscriptionId), default));
    }
}
