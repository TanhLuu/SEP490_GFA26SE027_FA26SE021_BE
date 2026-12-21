using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments.Commands.Refresh;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Commands.Refresh;

/// <summary>
/// A payer or reader of the invoice asks PayOS again. Only a full verified payment that matches the checkout settles the
/// invoice, exactly once; the Super Admin never reaches what a company pays an association.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RefreshCommandHandlerTests
{
    private readonly PaymentWorld _w = new();
    private int _queries;

    private Task Refresh(Guid intent, BillingIdentity? who = null) =>
        new RefreshCommandHandler(_w.Settlement(), _w.Ledger, Who.Actor(who ?? Who.SuperAdmin())).Handle(new RefreshCommand(intent), default);

    private void PayOsAnswers(decimal amount, string status, long paid = 0, string? reference = null) =>
        _w.PayOs.Query = o => { _queries++; return Make.State(o, amount, status, paid, reference); };

    [Trait("Type", "N")]
    [Fact]
    public async Task PaidCheckoutSettlesTheInvoiceWithItsReceipt()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        PayOsAnswers(2000000m, "PAID", 2000000, "REF001");

        await Refresh(intent.PaymentIntentId);

        Assert.Equal((PaymentIntentStatus.SUCCEEDED, InvoiceStatus.PAID, 2000000m), (intent.Status, invoice.Status, invoice.PaidAmount));
        var payment = Assert.Single(_w.Ledger.Transactions);
        Assert.Equal(("PAYOS-REF001", invoice.InvoiceId, 2000000m), (payment.ProviderTransactionId, payment.InvoiceId, payment.Amount));
        Assert.Equal(payment.PaymentTransactionId, Assert.Single(_w.Ledger.Receipts).PaymentTransactionId);
        Assert.Equal(InvoiceStatus.PAID, Assert.Single(_w.Ledger.History).ToStatus);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task UnderpaymentDoesNotSettle()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        PayOsAnswers(2000000m, "UNDERPAID", 1000000, "REF002");

        await Refresh(intent.PaymentIntentId);

        // The partial amount is remembered on the checkout; the invoice stays open.
        Assert.Equal((InvoiceStatus.ISSUED, 0m, (decimal?)1000000m), (invoice.Status, invoice.PaidAmount, intent.ProviderAmountPaid));
        Assert.Empty(_w.Ledger.Transactions);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task PayOsResultForAnotherAmountIsRejected()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        PayOsAnswers(1000000m, "PAID", 1000000, "REF003");

        await Expect.Failure(() => Refresh(intent.PaymentIntentId), "PAYOS_RESULT_MISMATCH");

        Assert.Equal((InvoiceStatus.ISSUED, PaymentIntentStatus.PENDING), (invoice.Status, intent.Status));
        Assert.Empty(_w.Ledger.Transactions);
        Assert.Equal(0, _w.Ledger.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task UnrelatedCompanyIsForbidden()
    {
        var invoice = _w.MemberInvoice();
        var intent = _w.Attempt(invoice);

        await Expect.Failure(() => Refresh(intent.PaymentIntentId, Who.Owner(Guid.NewGuid())), "PAYMENT_SCOPE_FORBIDDEN");

        Assert.Equal(0, _queries);
    }
}
