using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.RenewTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands;

// FN-016-02 Purchase renewal or change plan
public sealed class RenewTenantSubscriptionTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    private Task<SubscriptionChangeResponse> Renew(Guid? expectedVersion = null) =>
        new RenewTenantSubscriptionCommandHandler(_w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, new(expectedVersion ?? _w.Store.Target.PlanVersionId, _w.Store.Row!.Subscriptions[0].SubscriptionId)), default);

    [Fact, UnitCase("FN-016-02", "UTCID03", "A", Pre = "An unpaid purchase already exists", Input = "Another renewal",
        Return = "No second term or invoice", Exception = "ConflictException")]
    public async Task FN016_02_UTCID03_ExistingPendingPurchaseBlocksDuplicateInvoice()
    {
        await Renew();

        await Assert.ThrowsAsync<ConflictException>(() => Renew());
        Assert.Single(_w.Store.Row!.Subscriptions, s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT);
        Assert.Single(_w.Store.Outbox);
        Assert.Equal(1, _w.Store.Saves);
    }
}
