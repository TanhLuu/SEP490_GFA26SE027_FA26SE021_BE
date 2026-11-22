using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.RenewTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands.RenewTenantSubscription;

public sealed class RenewTenantSubscriptionCommandHandlerTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    private Task<SubscriptionChangeResponse> Renew(Guid? expectedVersion = null) =>
        new RenewTenantSubscriptionCommandHandler(_w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, new(expectedVersion ?? _w.Store.Target.PlanVersionId, _w.Store.Row!.Subscriptions[0].SubscriptionId)), default);

    [Fact]
    public async Task ExistingPendingPurchaseBlocksDuplicateInvoice()
    {
        await Renew();

        await Assert.ThrowsAsync<ConflictException>(() => Renew());
        Assert.Single(_w.Store.Row!.Subscriptions, s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT);
        Assert.Single(_w.Store.Outbox);
        Assert.Equal(1, _w.Store.Saves);
    }
}
