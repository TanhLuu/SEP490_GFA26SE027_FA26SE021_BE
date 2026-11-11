using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Queries.GetInitialPaymentInvoice;

namespace BizConnect.PlatformTenant.UnitTests.Features.InitialSubscriptionPayments.Queries;

// FN-012-03 Track and complete activation
public sealed class GetInitialPaymentInvoiceTests
{
    private readonly FakeOnboardingStore _store = new();
    private readonly FakeIntegrationTransport _billing = new();
    private readonly TestAccount _actor = new();
    public GetInitialPaymentInvoiceTests() => TestData.Term(_store.Tenant!, _store.Version, paid: false);

    private Task<JsonElement> Read() =>
        new GetInitialPaymentInvoiceQueryHandler(_store, _actor, _billing, _billing).Handle(new(_store.Registration!.AssociationRegistrationId), default);

    [Fact, UnitCase("FN-012-03", "UTCID07", "N", Pre = "Caller owns the established registration and pending initial term", Input = "GetInitialPaymentInvoice request",
        Return = "Billing response; source and tenant scope bound correctly", Exception = "None")]
    public async Task FN012_03_UTCID07_ForwardsOnlyOwnedInitialPurchase()
    {
        var result = await Read();

        Assert.Equal("invoice-1", result.GetProperty("invoiceId").GetString());
        var call = Assert.Single(_billing.BillingCalls);

        Assert.Equal((HttpMethod.Get, TestData.TenantId), (call.Method, call.Tenant));
        Assert.Contains(_store.Tenant!.Subscriptions[0].SubscriptionId.ToString("D"), call.Path);
    }
}
