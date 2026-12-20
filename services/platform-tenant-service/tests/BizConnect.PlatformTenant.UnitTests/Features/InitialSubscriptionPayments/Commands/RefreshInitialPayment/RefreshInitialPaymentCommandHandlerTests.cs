using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.RefreshInitialPayment;

namespace BizConnect.PlatformTenant.UnitTests.Features.InitialSubscriptionPayments.Commands.RefreshInitialPayment;

/// <summary>
/// Refresh payment status only for the owned initial purchase.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RefreshInitialPaymentCommandHandlerTests
{
    private readonly FakeOnboardingStore _store = new();
    private readonly FakeIntegrationTransport _billing = new();
    private readonly TestAccount _actor = new();
    public RefreshInitialPaymentCommandHandlerTests() => TestData.Term(_store.Tenant!, _store.Version, paid: false);

    private Task<JsonElement> Refresh() =>
        new RefreshInitialPaymentCommandHandler(_store, _actor, _billing, _billing).Handle(new(_store.Registration!.AssociationRegistrationId, Guid.NewGuid()), default);

    [Fact]
    public async Task ForwardsOnlyOwnedInitialPurchase()
    {
        var result = await Refresh();

        Assert.Equal("invoice-1", result.GetProperty("invoiceId").GetString());
        var call = Assert.Single(_billing.BillingCalls);

        Assert.Equal(("REFRESH_PAYMENT", TestData.TenantId), (call.Operation, call.Tenant));
        Assert.Equal(_store.Tenant!.Subscriptions[0].SubscriptionId, call.Subscription);
        Assert.Single(_billing.Synchronizations);
    }

    [Fact]
    public async Task UnauthorizedActorThrows()
    {
        _actor.AccountId = Guid.NewGuid();
        await Assert.ThrowsAnyAsync<Exception>(() => Refresh());
    }

    [Fact]
    public async Task EmptyRegistrationIdBoundaryThrows()
    {
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new RefreshInitialPaymentCommandHandler(_store, _actor, _billing, _billing).Handle(new(Guid.Empty, Guid.NewGuid()), default));
    }
}
