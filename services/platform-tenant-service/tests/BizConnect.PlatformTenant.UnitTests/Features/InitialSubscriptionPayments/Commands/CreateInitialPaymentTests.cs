using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.CreateInitialPayment;

namespace BizConnect.PlatformTenant.UnitTests.Features.InitialSubscriptionPayments.Commands;

// FN-012-03 Track and complete activation
public sealed class CreateInitialPaymentTests
{
    private readonly FakeOnboardingStore _store = new();
    private readonly FakeIntegrationTransport _billing = new();
    private readonly TestAccount _actor = new();
    public CreateInitialPaymentTests() => TestData.Term(_store.Tenant!, _store.Version, paid: false);

    private Task<JsonElement> Create() =>
        new CreateInitialPaymentCommandHandler(_store, _actor, _billing, _billing).Handle(new(_store.Registration!.AssociationRegistrationId, Guid.NewGuid()), default);

    [Fact, UnitCase("FN-012-03", "UTCID06", "N", Pre = "Caller owns the established registration and pending initial term", Input = "CreateInitialPayment request",
        Return = "Billing response; source and tenant scope bound correctly", Exception = "None")]
    public async Task FN012_03_UTCID06_ForwardsOnlyOwnedInitialPurchase()
    {
        var result = await Create();

        Assert.Equal("invoice-1", result.GetProperty("invoiceId").GetString());
        var call = Assert.Single(_billing.BillingCalls);

        Assert.Equal((HttpMethod.Post, TestData.TenantId), (call.Method, call.Tenant));
        Assert.Contains(_store.Tenant!.Subscriptions[0].SubscriptionId.ToString("D"), call.Path);
    }
}
