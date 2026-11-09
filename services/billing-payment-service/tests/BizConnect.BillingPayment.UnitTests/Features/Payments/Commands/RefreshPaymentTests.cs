using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments.Commands.Refresh;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Commands;

public sealed class RefreshPaymentTests
{
    private readonly PaymentWorld _w = new();

    private Task Refresh(Guid intent, BillingIdentity? who = null) =>
        new RefreshCommandHandler(_w.Settlement(), _w.Ledger, Who.Actor(who ?? Who.SuperAdmin()), _w.Clock).Handle(new RefreshCommand(intent), default);

    // FN-053-02 Look up, refresh and reconcile payment
    [Fact, UnitCase("FN-053-02", "UTCID01", "N", Pre = "Platform invoice 2,000,000 with PENDING checkout; PayOS reports PAID ref REF001", Input = "refresh",
        Return = "Intent SUCCEEDED; invoice PAID; 1 transaction PAYOS-REF001; 1 receipt")]
    public async Task FN053_02_UTCID01_PaidCheckoutSettlesInvoice()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF001");

        await Refresh(intent.PaymentIntentId);

        Assert.Equal(PaymentIntentStatus.SUCCEEDED, intent.Status);
        Assert.Equal(InvoiceStatus.PAID, invoice.Status);
        Assert.Equal("PAYOS-REF001", Assert.Single(_w.Ledger.Transactions).ProviderTransactionId);
        Assert.Equal(invoice.InvoiceId, Assert.Single(_w.Ledger.Transactions).InvoiceId);
        Assert.Equal(invoice.PaidAmount, await _w.Ledger.ReceivedAsync(invoice.InvoiceId, default));
        Assert.Single(_w.Ledger.Receipts);
    }

    [Fact, UnitCase("FN-053-02", "UTCID02", "N", Pre = "PayOS reports PENDING", Input = "refresh", Return = "Intent PENDING; invoice ISSUED; no transaction")]
    public async Task FN053_02_UTCID02_PendingChangesNothing()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PENDING");

        await Refresh(intent.PaymentIntentId);

        Assert.Equal(PaymentIntentStatus.PENDING, intent.Status);
        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
        Assert.Empty(_w.Ledger.Transactions);
    }

    [Fact, UnitCase("FN-053-02", "UTCID03", "B", Pre = "PayOS reports UNDERPAID 1,000,000 of 2,000,000", Input = "refresh", Return = "Invoice still ISSUED; amount seen 1,000,000")]
    public async Task FN053_02_UTCID03_UnderpaymentDoesNotSettle()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "UNDERPAID", 1000000, "REF002");

        await Refresh(intent.PaymentIntentId);

        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
        Assert.Equal(1000000m, intent.ProviderAmountPaid);
    }

    [Fact, UnitCase("FN-053-02", "UTCID04", "A", Pre = "None", Input = "unknown payment id", Return = "No data", Exception = "BillingException 404 PAYMENT_INTENT_NOT_FOUND")]
    public Task FN053_02_UTCID04_UnknownPayment() => Expect.Failure(() => Refresh(Guid.NewGuid()), "PAYMENT_INTENT_NOT_FOUND");

    [Fact, UnitCase("FN-053-02", "UTCID05", "A", Pre = "Platform invoice of T1", Input = "a business owner refreshes the checkout", Return = "No data",
        Exception = "BillingException 403 PAYMENT_SCOPE_FORBIDDEN")]
    public Task FN053_02_UTCID05_OutsiderCannotRefresh() => Expect.Failure(
        () => Refresh(_w.PlatformCheckout().Intent.PaymentIntentId, Who.Owner(_w.Company)), "PAYMENT_SCOPE_FORBIDDEN");

    [Fact, UnitCase("FN-053-02", "UTCID07", "B", Pre = "Checkout already settled PAID with its receipt", Input = "refresh again (PayOS still PAID)", Return = "Still 1 transaction and 1 receipt")]
    public async Task FN053_02_UTCID07_RepeatedRefreshDoesNotDuplicate()
    {
        var (_, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF001");
        await Refresh(intent.PaymentIntentId);

        await Refresh(intent.PaymentIntentId);

        Assert.Single(_w.Ledger.Transactions);
        Assert.Single(_w.Ledger.Receipts);
    }

    // FN-054-02 Track cancellation sync to source business
    [Fact, UnitCase("FN-054-02", "UTCID05", "N", Pre = "Payer cancelled the only checkout on the PayOS page", Input = "refresh shows CANCELLED, nothing paid",
        Return = "Intent CANCELLED; invoice VOID by system; status event emitted")]
    public async Task FN054_02_UTCID05_ProviderCancellationVoidsInvoice()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "CANCELLED");

        await Refresh(intent.PaymentIntentId);

        Assert.Equal(PaymentIntentStatus.CANCELLED, intent.Status);
        Assert.Equal(InvoiceStatus.VOID, invoice.Status);
        Assert.Single(_w.Ledger.Events);
    }
}
