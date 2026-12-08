using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentReconcileEventFee;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Commands.PaymentReconcileEventFee;

public sealed class PaymentReconcileEventFeeCommandHandlerTests
{
    private readonly PaymentWorld _w = new();
    private int _queries;

    private Invoice EventInvoice() => _w.Ledger.Add(Make.EventFee(_w.Tenant, _w.Company, Guid.NewGuid()));

    private Task Reconcile(Guid registration, BillingServiceActor? caller = null) =>
        new PaymentReconcileEventFeeCommandHandler(_w.Destinations(), _w.Settlement(), _w.Ledger, _w.Ledger, _w.PayOs)
            .Handle(new(_w.Tenant, registration, caller ?? Services.Caller("community-event-service", _w.Tenant, "billing.event-fee.read")), default);

    [Fact]
    public async Task PaidCheckoutSettlesRegistrationInvoice()
    {
        var invoice = EventInvoice();
        var intent = _w.Attempt(invoice);
        _w.PayOs.Query = o => { _queries++; return Make.State(o, invoice.TotalAmount, "PAID", (long)invoice.TotalAmount, "REF-EVT"); };

        await Reconcile(invoice.SourceId);

        Assert.Equal((PaymentIntentStatus.SUCCEEDED, InvoiceStatus.PAID), (intent.Status, invoice.Status));
        Assert.Equal(1, _queries);
    }

    [Fact]
    public async Task ClosedCheckoutsAreNotQueried()
    {
        var invoice = EventInvoice();
        _w.Attempt(invoice, PaymentIntentStatus.CANCELLED);
        _w.PayOs.Query = o => { _queries++; return Make.State(o, invoice.TotalAmount, "CANCELLED"); };

        await Reconcile(invoice.SourceId);

        Assert.Equal(0, _queries);
        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
    }

    [Fact]
    public Task WrongServiceCallerIsForbidden() =>
        Assert.ThrowsAsync<BillingException>(() => Reconcile(Guid.NewGuid(), Services.Caller("other-service", _w.Tenant, "billing.event-fee.read")));
}
