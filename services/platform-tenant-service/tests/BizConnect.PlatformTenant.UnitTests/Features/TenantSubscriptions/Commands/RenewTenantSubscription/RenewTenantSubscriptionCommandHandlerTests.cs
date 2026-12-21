using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.RenewTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands.RenewTenantSubscription;

/// <summary>
/// Require a plan version and current subscription. A pending renewal must not produce a second invoice.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RenewTenantSubscriptionCommandHandlerTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    private Task<SubscriptionChangeResponse> Renew(Guid? expectedVersion = null) =>
        new RenewTenantSubscriptionCommandHandler(_w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, new(expectedVersion ?? _w.Store.Target.PlanVersionId, _w.Store.Row!.Subscriptions[0].SubscriptionId)), default);

    [Trait("Type", "A")]
    [Fact]
    public async Task ExistingPendingPurchaseBlocksDuplicateInvoice()
    {
        await Renew();

        await Assert.ThrowsAsync<ConflictException>(() => Renew());
        Assert.Single(_w.Store.Row!.Subscriptions, s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT);
        Assert.Single(_w.Store.Outbox);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task MissingPlanVersionDoesNotCreateAnInvoice()
    {
        var count = _w.Store.Row!.Subscriptions.Count;

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Renew(Guid.Empty));

        // Refuse the request before scheduling billing or changing the current term.
        Assert.Equal(count, _w.Store.Row.Subscriptions.Count);
        Assert.Empty(_w.Store.Outbox);
        Assert.Equal(0, _w.Store.Saves);
    }
}
