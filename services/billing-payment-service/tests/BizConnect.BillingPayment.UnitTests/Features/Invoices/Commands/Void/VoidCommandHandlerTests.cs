using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.Invoices.Commands.Void;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Invoices.Commands.Void;

/// <summary>
/// Only the receiver voids an unpaid invoice, and only after PayOS confirms every open checkout closed without money.
/// </summary>
[Trait("Scope", "Core")]
public sealed class VoidCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    // The controller always sends VOID as the target of this command.
    private Task<InvoiceResultV1> Void(BillingIdentity who, Invoice invoice, long? version = 2) =>
        new VoidCommandHandler(_w.Cancellation(who), _w.Ledger, Who.Actor(who), _w.Clock)
            .Handle(new VoidCommand(_w.Tenant, invoice.InvoiceId, InvoiceStatus.VOID, new InvoiceAction { Version = version }), default);

    private BillingIdentity Association => Who.Association(_w.Tenant);

    private void NothingWritten(Invoice invoice, InvoiceStatus status)
    {
        Assert.Equal(status, invoice.Status);
        Assert.Empty(_w.Ledger.History);
        Assert.Empty(_w.Ledger.Events);
        Assert.Equal(0, _w.Ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ReceiverVoidsUnpaidMembershipInvoice()
    {
        var invoice = _w.MemberInvoice();

        var view = await Void(Association, invoice);

        Assert.Equal(InvoiceStatus.VOID, view.Status);
        var history = Assert.Single(_w.Ledger.History);
        Assert.Equal((InvoiceStatus.ISSUED, InvoiceStatus.VOID, ActorType.ACCOUNT), (history.FromStatus, history.ToStatus, history.ChangedByType));
        Assert.Equal(InvoiceEvents.StatusChanged, Assert.Single(_w.Ledger.Events).EventType);
        Assert.Equal(1, _w.Ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task OpenCheckoutIsClosedAtPayOsBeforeVoiding()
    {
        var invoice = _w.MemberInvoice();
        var intent = _w.Attempt(invoice);
        _w.PayOs.Query = o => Make.State(o, invoice.TotalAmount, "PENDING");
        _w.PayOs.Cancel = o => Make.State(o, invoice.TotalAmount, "CANCELLED");

        await Void(Association, invoice);

        Assert.Equal((PaymentIntentStatus.CANCELLED, (decimal?)0m, InvoiceStatus.VOID), (intent.Status, intent.ProviderAmountPaid, invoice.Status));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CheckoutPaidAtPayOsKeepsTheInvoice()
    {
        var invoice = _w.MemberInvoice();
        var intent = _w.Attempt(invoice);
        // PayOS already received the money although no webhook settled the invoice yet.
        _w.PayOs.Query = o => Make.State(o, invoice.TotalAmount, "PAID", (long)invoice.TotalAmount, "REF-LATE");

        await Expect.Failure(() => Void(Association, invoice), "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");

        Assert.Equal(PaymentIntentStatus.PENDING, intent.Status);
        NothingWritten(invoice, InvoiceStatus.ISSUED);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CheckoutStillOpenAfterCancelKeepsTheInvoice()
    {
        var invoice = _w.MemberInvoice();
        _w.Attempt(invoice);
        _w.PayOs.Query = o => Make.State(o, invoice.TotalAmount, "PENDING");
        _w.PayOs.Cancel = o => Make.State(o, invoice.TotalAmount, "PROCESSING");

        await Expect.Failure(() => Void(Association, invoice), "SUBSCRIPTION_PAYMENT_CANCELLATION_PENDING");

        NothingWritten(invoice, InvoiceStatus.ISSUED);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task PaidInvoiceCannotBeVoided()
    {
        var invoice = _w.MemberInvoice(status: InvoiceStatus.PAID);

        await Expect.Failure(() => Void(Association, invoice), "INVALID_INVOICE_TRANSITION");

        NothingWritten(invoice, InvoiceStatus.PAID);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionIsRejected()
    {
        var invoice = _w.MemberInvoice();

        await Expect.Failure(() => Void(Association, invoice, version: 99), "INVOICE_VERSION_CONFLICT");

        NothingWritten(invoice, InvoiceStatus.ISSUED);
    }
}
