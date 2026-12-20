using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.CreateInitialPayment;

namespace BizConnect.PlatformTenant.UnitTests.Features.InitialSubscriptionPayments.Commands.CreateInitialPayment;

/// <summary>
/// Create an initial payment only for the authorized registration and a non-empty registration ID.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateInitialPaymentCommandHandlerTests
{
    private readonly FakeOnboardingStore _store = new();
    private readonly FakeIntegrationTransport _billing = new();
    private readonly TestAccount _actor = new();
    public CreateInitialPaymentCommandHandlerTests() => TestData.Term(_store.Tenant!, _store.Version, paid: false);

    private Task<JsonElement> Create() =>
        new CreateInitialPaymentCommandHandler(_store, _actor, _billing, _billing).Handle(new(_store.Registration!.AssociationRegistrationId, Guid.NewGuid()), default);

    [Fact]
    public async Task ForwardsOnlyOwnedInitialPurchase()
    {
        var result = await Create();

        Assert.Equal("invoice-1", result.GetProperty("invoiceId").GetString());
        var call = Assert.Single(_billing.BillingCalls);

        Assert.Equal(("CREATE_PAYMENT", TestData.TenantId), (call.Operation, call.Tenant));
        Assert.Equal(_store.Tenant!.Subscriptions[0].SubscriptionId, call.Subscription);
    }

    [Fact]
    public async Task UnauthorizedActorThrows()
    {
        _actor.AccountId = Guid.NewGuid();
        await Assert.ThrowsAnyAsync<Exception>(() => Create());
    }

    [Fact]
    public async Task EmptyRegistrationIdBoundaryThrows()
    {
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new CreateInitialPaymentCommandHandler(_store, _actor, _billing, _billing).Handle(new(Guid.Empty, Guid.NewGuid()), default));
    }
}
