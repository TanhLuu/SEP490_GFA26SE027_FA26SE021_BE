using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using PlatformInvoice = BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Create;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PlatformSubscriptionInvoices.Commands.Create;

/// <summary>
/// Platform Tenant bills one subscription change once: the association pays the platform the plan price it sent.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _subscription = Guid.NewGuid();
    private readonly Guid _plan = Guid.NewGuid();
    private readonly Ledger _ledger = new();

    private PlatformSubscriptionInvoiceRequestV1 Request(decimal amount = 2000000m, string period = "YEARLY", string operation = "RENEW", Guid? plan = null) =>
        new(_subscription, _tenant, plan ?? _plan, amount, period, operation, TestData.T0.AddDays(7), "Gói Chuyên nghiệp");

    private Task<MembershipFeeInvoiceOutcome> Create(PlatformSubscriptionInvoiceRequestV1 request, BillingServiceActor? caller = null) =>
        new PlatformInvoice.CreateCommandHandler(_ledger, _ledger, caller ?? Services.Platform(_tenant), new FixedClock())
            .Handle(new PlatformInvoice.CreateCommand(request), default);

    private async Task Refused(PlatformSubscriptionInvoiceRequestV1 request, string code, BillingServiceActor? caller = null)
    {
        await Expect.Failure(() => Create(request, caller), code);
        Assert.Empty(_ledger.Invoices);
        Assert.Equal(0, _ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task IssuesRenewalInvoiceToThePlatform()
    {
        var outcome = await Create(Request());

        Assert.True(outcome.Created);
        var invoice = outcome.Invoice;
        Assert.Equal((PayerType.TENANT, _tenant, PayeeType.PLATFORM, (Guid?)null), (invoice.PayerType, invoice.PayerId, invoice.PayeeType, invoice.PayeeId));
        Assert.Equal((InvoiceStatus.ISSUED, 2000000m, (Guid?)_plan), (invoice.Status, invoice.TotalAmount, invoice.PriceSourceId));
        Assert.Equal("Gói nền tảng: Gói Chuyên nghiệp (gia hạn, theo năm)", invoice.Description);
        Assert.Equal(InvoiceEvents.StatusChanged, Assert.Single(_ledger.Events).EventType);
        Assert.Equal(1, _ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RetryReturnsTheSameInvoice()
    {
        var first = await Create(Request());

        var again = await Create(Request());

        Assert.False(again.Created);
        Assert.Equal(first.Invoice.InvoiceId, again.Invoice.InvoiceId);
        Assert.Single(_ledger.Invoices);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RetryWithAnotherPlanVersionIsAConflict()
    {
        await Create(Request());

        await Expect.Failure(() => Create(Request(plan: Guid.NewGuid())), "SOURCE_IDEMPOTENCY_CONFLICT");

        Assert.Single(_ledger.Invoices);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task OnlyPlatformTenantBillsSubscriptions() =>
        Refused(Request(), "PLATFORM_SUBSCRIPTION_CALLER_FORBIDDEN", Services.Caller("company-membership-service", _tenant, "billing.platform-subscription.create"));
}
