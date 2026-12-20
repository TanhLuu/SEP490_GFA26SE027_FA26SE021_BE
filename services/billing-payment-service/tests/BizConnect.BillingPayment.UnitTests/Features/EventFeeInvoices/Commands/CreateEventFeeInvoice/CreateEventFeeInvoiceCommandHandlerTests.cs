using System.Globalization;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Commands.CreateEventFeeInvoice;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.EventFeeInvoices.Commands.CreateEventFeeInvoice;

/// <summary>
/// Community &amp; Event bills one registration once, at an amount PayOS can collect, payable by the registering company
/// to the association.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateEventFeeInvoiceCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _company = Guid.NewGuid();
    private readonly Guid _event = Guid.NewGuid();
    private readonly Guid _registration = Guid.NewGuid();
    private readonly Ledger _ledger = new();

    private EventFeeInvoiceRequestV1 Registration(decimal amount = 300000m, Guid? registration = null) =>
        new(_tenant, _event, registration ?? _registration, _company, TestData.T0.AddDays(1), amount, "Hội thảo xuất khẩu");

    private Task<MembershipFeeInvoiceOutcome> Create(EventFeeInvoiceRequestV1 request, BillingServiceActor? caller = null) =>
        new CreateEventFeeInvoiceCommandHandler(_ledger, _ledger, caller ?? Services.Events(_tenant), new FixedClock())
            .Handle(new CreateEventFeeInvoiceCommand(request), default);

    private async Task Refused(EventFeeInvoiceRequestV1 request, string code, BillingServiceActor? caller = null)
    {
        await Expect.Failure(() => Create(request, caller), code);
        Assert.Empty(_ledger.Invoices);
        Assert.Equal(0, _ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task IssuesInvoiceForTheRegistration()
    {
        var outcome = await Create(Registration());

        Assert.True(outcome.Created);
        var invoice = outcome.Invoice;
        Assert.Equal((InvoiceStatus.ISSUED, InvoiceSourceType.EVENT_FEE, _registration, 300000m), (invoice.Status, invoice.SourceType, invoice.SourceId, invoice.TotalAmount));
        Assert.Equal(("EVENT", (Guid?)_event, _company, (Guid?)_tenant), (invoice.PriceSourceType, invoice.PriceSourceId, invoice.PayerId, invoice.PayeeId));
        Assert.Equal("Phí tham dự sự kiện: Hội thảo xuất khẩu", invoice.Description);
        Assert.Equal(InvoiceEvents.StatusChanged, Assert.Single(_ledger.Events).EventType);
        Assert.Equal(1, _ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RetryReturnsTheSameInvoice()
    {
        var first = await Create(Registration());

        var again = await Create(Registration());

        Assert.False(again.Created);
        Assert.Equal(first.Invoice.InvoiceId, again.Invoice.InvoiceId);
        Assert.Single(_ledger.Invoices);
        Assert.Single(_ledger.Events);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RetryWithAnotherAmountIsAConflict()
    {
        await Create(Registration());

        await Expect.Failure(() => Create(Registration(450000m)), "SOURCE_IDEMPOTENCY_CONFLICT");

        Assert.Equal(300000m, Assert.Single(_ledger.Invoices.Values).TotalAmount);
    }

    // PayOS collects whole dong from 1,000 to 50,000,000.
    [Trait("Type", "B")]
    [Theory]
    [InlineData("1000")]
    [InlineData("50000000")]
    public async Task AmountsAtThePayOsLimitsAreAccepted(string amount)
    {
        var outcome = await Create(Registration(decimal.Parse(amount, CultureInfo.InvariantCulture)));

        Assert.True(outcome.Created);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task CallerBoundToAnotherAssociationIsRejected() =>
        Refused(Registration(), "EVENT_FEE_CALLER_FORBIDDEN", Services.Events(Guid.NewGuid()));
}
