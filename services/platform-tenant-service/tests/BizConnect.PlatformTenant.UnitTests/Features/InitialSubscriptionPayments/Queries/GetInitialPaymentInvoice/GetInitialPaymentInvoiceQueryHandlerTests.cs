using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Queries.GetInitialPaymentInvoice;

namespace BizConnect.PlatformTenant.UnitTests.Features.InitialSubscriptionPayments.Queries.GetInitialPaymentInvoice;

/// <summary>
/// Read only the invoice belonging to the initial purchase in scope.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetInitialPaymentInvoiceQueryHandlerTests
{
    private readonly FakeOnboardingStore _store = new();
    private readonly FakeIntegrationTransport _billing = new();
    private readonly TestAccount _actor = new();
    public GetInitialPaymentInvoiceQueryHandlerTests() => TestData.Term(_store.Tenant!, _store.Version, paid: false);

    private Task<JsonElement> Read() =>
        new GetInitialPaymentInvoiceQueryHandler(_store, _actor, _billing, _billing).Handle(new(_store.Registration!.AssociationRegistrationId), default);

    [Fact]
    public async Task ForwardsOnlyOwnedInitialPurchase()
    {
        var result = await Read();

        Assert.Equal("invoice-1", result.GetProperty("invoiceId").GetString());
        var call = Assert.Single(_billing.BillingCalls);

        Assert.Equal(("GET_INVOICE", TestData.TenantId), (call.Operation, call.Tenant));
        Assert.Equal(_store.Tenant!.Subscriptions[0].SubscriptionId, call.Subscription);
    }

    [Fact]
    public async Task AnotherAccountCannotReadTheInvoiceEvenWithAValidRegistrationId()
    {
        _actor.AccountId = Guid.NewGuid();

        await Assert.ThrowsAsync<NotFoundException>(() => Read());
        Assert.Empty(_billing.BillingCalls);
    }

    [Fact]
    public async Task AnUnauthenticatedRequestDoesNotReachBilling()
    {
        _actor.IsAuthenticated = false;

        await Assert.ThrowsAsync<ForbiddenException>(() => Read());
        Assert.Empty(_billing.BillingCalls);
    }

    [Fact]
    public async Task NoInvoiceBeforeInitialPlanSelection()
    {
        var store = new FakeOnboardingStore();
        var handler = new GetInitialPaymentInvoiceQueryHandler(store, _actor, _billing, _billing);

        await Assert.ThrowsAsync<ConflictException>(() =>
            handler.Handle(new(store.Registration!.AssociationRegistrationId), default));
        Assert.Empty(_billing.BillingCalls);
    }
}
