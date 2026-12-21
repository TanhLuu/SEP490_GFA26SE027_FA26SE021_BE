using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentReconcileEventFee;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Commands.PaymentReconcileEventFee;

/// <summary>
/// Before Community &amp; Event decides a registration, Billing asks PayOS about each open checkout and settles the answer.
/// Money that arrives after the invoice closed is recorded on the checkout, never booked on the invoice.
/// </summary>
[Trait("Scope", "Core")]
public sealed class PaymentReconcileEventFeeCommandHandlerTests
{
    private readonly PaymentWorld _w = new();
    private int _queries;

    private Invoice EventInvoice(InvoiceStatus status = InvoiceStatus.ISSUED) => _w.Ledger.Add(Make.EventFee(_w.Tenant, _w.Company, Guid.NewGuid(), status));

    private void PayOsAnswers(Invoice invoice, string status, long paid = 0, string? reference = null) =>
        _w.PayOs.Query = o => { _queries++; return Make.State(o, invoice.TotalAmount, status, paid, reference); };

    private Task Reconcile(Guid registration, BillingServiceActor? caller = null) =>
        new PaymentReconcileEventFeeCommandHandler(_w.Destinations(), _w.Settlement(), _w.Ledger, _w.Ledger, _w.PayOs)
            .Handle(new(_w.Tenant, registration, caller ?? Services.Caller("community-event-service", _w.Tenant, "billing.event-fee.read")), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task PaidCheckoutSettlesTheRegistrationInvoice()
    {
        var invoice = EventInvoice();
        var intent = _w.Attempt(invoice);
        PayOsAnswers(invoice, "PAID", (long)invoice.TotalAmount, "REF-EVT");

        await Reconcile(invoice.SourceId);

        Assert.Equal((PaymentIntentStatus.SUCCEEDED, InvoiceStatus.PAID, 300000m), (intent.Status, invoice.Status, invoice.PaidAmount));
        Assert.Equal("PAYOS-REF-EVT", Assert.Single(_w.Ledger.Transactions).ProviderTransactionId);
        Assert.Single(_w.Ledger.Receipts);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task UnpaidCheckoutLeavesTheInvoiceOpen()
    {
        var invoice = EventInvoice();
        var intent = _w.Attempt(invoice);
        PayOsAnswers(invoice, "PENDING");

        await Reconcile(invoice.SourceId);

        Assert.Equal((PaymentIntentStatus.PENDING, InvoiceStatus.ISSUED), (intent.Status, invoice.Status));
        Assert.Empty(_w.Ledger.Transactions);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task PaymentAfterTheInvoiceWasVoidedIsNotBooked()
    {
        var invoice = EventInvoice(InvoiceStatus.VOID);
        var intent = _w.Attempt(invoice);
        PayOsAnswers(invoice, "PAID", (long)invoice.TotalAmount, "REF-LATE");

        await Reconcile(invoice.SourceId);

        // The verified amount stays on the checkout for manual reconciliation.
        Assert.Equal((InvoiceStatus.VOID, 0m, (decimal?)300000m), (invoice.Status, invoice.PaidAmount, intent.ProviderAmountPaid));
        Assert.Empty(_w.Ledger.Transactions);
        Assert.Empty(_w.Ledger.Receipts);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OnlyCommunityEventMayReconcile()
    {
        var invoice = EventInvoice();
        _w.Attempt(invoice);
        PayOsAnswers(invoice, "PAID", (long)invoice.TotalAmount, "REF-EVT");

        await Expect.Failure(() => Reconcile(invoice.SourceId, Services.Caller("other-service", _w.Tenant, "billing.event-fee.read")), "EVENT_FEE_CALLER_FORBIDDEN");

        Assert.Equal(0, _queries);
    }
}
