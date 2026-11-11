using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.Invoices.Commands.Void;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Invoices.Commands;

public sealed class VoidInvoiceTests
{
    private readonly PaymentWorld _w = new();

    private Task<InvoiceResultV1> Void(BillingIdentity who, Invoice invoice, long? version = 2) =>
        new VoidCommandHandler(_w.Cancellation(who), _w.Ledger, Who.Actor(who), _w.Clock).Handle(new VoidCommand(_w.Tenant, invoice.InvoiceId, InvoiceStatus.VOID, new InvoiceAction { Version = version }), default);

    private BillingIdentity Association => Who.Association(_w.Tenant);

    // FN-054-01 Cancel unpaid invoice by receiver
    [Fact, UnitCase("FN-054-01", "UTCID01", "N", Pre = "Association admin (receiver); ISSUED member invoice v2, no checkout", Input = "cancel with version 2",
        Return = "Invoice VOID; 1 history row; 1 status event")]
    public async Task FN054_01_UTCID01_ReceiverCancelsUnpaidInvoice()
    {
        var view = await Void(Association, _w.MemberInvoice());

        Assert.Equal(InvoiceStatus.VOID, view.Status);
        Assert.Single(_w.Ledger.History);
        Assert.Single(_w.Ledger.Events);
    }

    [Fact, UnitCase("FN-054-01", "UTCID03", "A", Pre = "Super admin; member invoice received by the association", Input = "cancel", Return = "Not cancelled",
        Exception = "BillingException 403 INVOICE_RECEIVER_REQUIRED")]
    public Task FN054_01_UTCID03_OnlyTheReceiverCancels() => Expect.Failure(() => Void(Who.SuperAdmin(), _w.MemberInvoice()), "INVOICE_RECEIVER_REQUIRED");

    [Fact, UnitCase("FN-054-01", "UTCID04", "A", Pre = "Invoice already PAID", Input = "cancel", Return = "Not cancelled (not a refund)", Exception = "BillingException INVALID_INVOICE_TRANSITION")]
    public Task FN054_01_UTCID04_PaidInvoiceCannotBeCancelled() =>
        Expect.Failure(() => Void(Association, _w.MemberInvoice(status: InvoiceStatus.PAID)), "INVALID_INVOICE_TRANSITION");

    [Fact, UnitCase("FN-054-01", "UTCID06", "B", Pre = "Association admin", Input = "cancel without version", Return = "Not cancelled", Exception = "BillingException 400 INVOICE_VERSION_REQUIRED")]
    public Task FN054_01_UTCID06_VersionRequired() => Expect.Failure(() => Void(Association, _w.MemberInvoice(), null), "INVOICE_VERSION_REQUIRED");

    [Fact, UnitCase("FN-054-01", "UTCID05", "A", Pre = "PayOS reports the open checkout as PAID", Input = "super admin cancels", Return = "No status event",
        Exception = "BillingException 409 SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED")]
    public async Task FN054_01_UTCID05_CollectedCheckoutBlocksCancel()
    {
        var (invoice, _) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF009");

        await Expect.Failure(() => Void(Who.SuperAdmin(), invoice), "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");
        Assert.Empty(_w.Ledger.Events);
    }

    [Fact, UnitCase("FN-054-01", "UTCID02", "N", Pre = "Only checkout already confirmed CANCELLED by PayOS, nothing paid", Input = "association cancels",
        Return = "Invoice VOID without asking PayOS again")]
    public async Task FN054_01_UTCID02_ProviderConfirmedClosedCheckoutIsNotQueriedAgain()
    {
        var invoice = _w.MemberInvoice();
        var intent = _w.Attempt(invoice, PaymentIntentStatus.CANCELLED);
        intent.ProviderAmountPaid = 0;
        intent.ProviderSyncedAt = _w.Clock.GetUtcNow();
        _w.PayOs.Query = _ => throw new InvalidOperationException("PayOS must not be queried");

        var view = await Void(Association, invoice);

        Assert.Equal(InvoiceStatus.VOID, view.Status);
    }
}
