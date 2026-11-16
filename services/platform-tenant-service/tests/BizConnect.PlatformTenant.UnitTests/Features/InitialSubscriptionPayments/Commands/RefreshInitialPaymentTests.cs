using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.RefreshInitialPayment;

namespace BizConnect.PlatformTenant.UnitTests.Features.InitialSubscriptionPayments.Commands;

// FN-012-03 Track and complete activation
public sealed class RefreshInitialPaymentTests
{
    private readonly FakeOnboardingStore _store = new();
    private readonly FakeIntegrationTransport _billing = new();
    private readonly TestAccount _actor = new();
    public RefreshInitialPaymentTests() => TestData.Term(_store.Tenant!, _store.Version, paid: false);

    private Task<JsonElement> Refresh() =>
        new RefreshInitialPaymentCommandHandler(_store, _actor, _billing, _billing).Handle(new(_store.Registration!.AssociationRegistrationId, Guid.NewGuid()), default);

    [Fact, UnitCase("FN-012-03", "UTCID06", "N", Pre = "Caller owns the established registration and pending initial term", Input = "RefreshInitialPayment request",
        Return = "Billing response; source and tenant scope bound correctly", Exception = "None")]
    public async Task FN012_03_UTCID06_ForwardsOnlyOwnedInitialPurchase()
    {
        var result = await Refresh();

        Assert.Equal("invoice-1", result.GetProperty("invoiceId").GetString());
        var call = Assert.Single(_billing.BillingCalls);

        Assert.Equal(("REFRESH_PAYMENT", TestData.TenantId), (call.Operation, call.Tenant));
        Assert.Equal(_store.Tenant!.Subscriptions[0].SubscriptionId, call.Subscription);
        Assert.Single(_billing.Synchronizations);
    }
}
