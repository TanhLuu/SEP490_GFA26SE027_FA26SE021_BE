using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCancelEventFees;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Commands.PaymentCancelEventFees;

public sealed class PaymentCancelEventFeesCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Invoice EventInvoice(InvoiceStatus status = InvoiceStatus.ISSUED) =>
        _w.Ledger.Add(Make.EventFee(_w.Tenant, _w.Company, Guid.NewGuid(), status));

    private Task Cancel(IReadOnlyList<Guid> registrations, Guid? operation = null, BillingServiceActor? caller = null, bool keepCollected = false) =>
        new PaymentCancelEventFeesCommandHandler(_w.Cancellation(null), _w.Settlement(), _w.Ledger, _w.Ledger, _w.Ledger, _w.Clock)
            .Handle(new(_w.Tenant, operation ?? Guid.NewGuid(), registrations, caller ?? Services.Events(_w.Tenant), keepCollected), default);

    private Invoice PaidEventInvoice()
    {
        var invoice = EventInvoice(InvoiceStatus.PAID);
        invoice.PaidAmount = invoice.TotalAmount;
        return invoice;
    }

    [Fact]
    public async Task UnpaidRegistrationsAreVoided()
    {
        var (first, second) = (EventInvoice(), EventInvoice());

        await Cancel([first.SourceId, second.SourceId]);

        Assert.Equal((InvoiceStatus.VOID, InvoiceStatus.VOID), (first.Status, second.Status));
        Assert.Equal(2, _w.Ledger.History.Count);
    }

    [Fact]
    public async Task OpenCheckoutIsClosedAtPayOsFirst()
    {
        var invoice = EventInvoice();
        var intent = _w.Attempt(invoice);
        _w.PayOs.Query = o => Make.State(o, invoice.TotalAmount, "PENDING");
        _w.PayOs.Cancel = o => Make.State(o, invoice.TotalAmount, "CANCELLED");

        await Cancel([invoice.SourceId]);

        Assert.Equal((PaymentIntentStatus.CANCELLED, InvoiceStatus.VOID), (intent.Status, invoice.Status));
    }

    [Fact]
    public async Task CollectedFeeBlocksRegistrationCancellation()
    {
        var (paid, unpaid) = (PaidEventInvoice(), EventInvoice());

        var error = await Assert.ThrowsAsync<BillingException>(() => Cancel([paid.SourceId, unpaid.SourceId]));

        Assert.Equal("EVENT_PAYMENT_ALREADY_COLLECTED", error.Code);
        Assert.Equal((InvoiceStatus.PAID, InvoiceStatus.ISSUED), (paid.Status, unpaid.Status));
    }

    [Fact]
    public async Task EventCancellationKeepsCollectedFeesAndVoidsTheRest()
    {
        var (paid, unpaid) = (PaidEventInvoice(), EventInvoice());

        await Cancel([paid.SourceId, unpaid.SourceId], keepCollected: true);

        Assert.Equal((InvoiceStatus.PAID, InvoiceStatus.VOID), (paid.Status, unpaid.Status));
        Assert.Single(_w.Ledger.History);
    }
}
