using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices.Commands.Void;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Invoices.Commands.Void;

public sealed class VoidCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<InvoiceResultV1> Void(BillingIdentity who, Invoice invoice, long? version = 2) =>
        new VoidCommandHandler(_w.Cancellation(who), _w.Ledger, Who.Actor(who), _w.Clock).Handle(new VoidCommand(_w.Tenant, invoice.InvoiceId, InvoiceStatus.VOID, new InvoiceAction { Version = version }), default);

    private BillingIdentity Association => Who.Association(_w.Tenant);

    [Fact]
    public async Task ReceiverCancelsUnpaidInvoice()
    {
        var view = await Void(Association, _w.MemberInvoice());

        Assert.Equal(InvoiceStatus.VOID, view.Status);
        Assert.Single(_w.Ledger.History);
        Assert.Single(_w.Ledger.Events);
    }

    [Fact]
    public Task OnlyTheReceiverCancels() => Expect.Failure(() => Void(Who.SuperAdmin(), _w.MemberInvoice()), "INVOICE_RECEIVER_REQUIRED");

    [Fact]
    public Task StaleVersionCannotVoid() =>
        Assert.ThrowsAsync<BillingException>(() => Void(Association, _w.MemberInvoice(), version: 99));
}
