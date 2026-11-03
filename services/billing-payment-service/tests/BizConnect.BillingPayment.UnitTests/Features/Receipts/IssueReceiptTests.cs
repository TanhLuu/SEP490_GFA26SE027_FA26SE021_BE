using BizConnect.BillingPayment.Application.Features.Receipts.Commands.ReceiptIssueAutomatically;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Receipts;

// FN-052-03 View issued receipts
public sealed class IssueReceiptTests
{
    private readonly PaymentWorld _w = new();

    /// <summary>Paid member invoice with its verified PayOS transaction and allocation.</summary>
    private (Invoice Invoice, PaymentTransaction Payment) Paid(PaymentIntentStatus intentStatus = PaymentIntentStatus.SUCCEEDED)
    {
        var invoice = _w.MemberInvoice(status: InvoiceStatus.PAID);
        var intent = _w.Attempt(invoice, intentStatus);
        var payment = new PaymentTransaction
        {
            PaymentTransactionId = Guid.NewGuid(), PaymentIntentId = intent.PaymentIntentId, ProviderTransactionId = "PAYOS-REF001", TransactionType = TransactionType.PAYMENT,
            Status = PaymentTransactionStatus.SUCCEEDED, Amount = invoice.TotalAmount, OccurredAt = TestData.T0, VerifiedAt = TestData.T0, CreatedAt = TestData.T0
        };
        _w.Ledger.AddTransaction(payment, new PaymentAllocation { PaymentAllocationId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, PaymentTransactionId = payment.PaymentTransactionId,
            AllocatedAmount = payment.Amount, AllocatedAt = TestData.T0 });
        return (invoice, payment);
    }

    private Task Issue(Invoice invoice, PaymentTransaction payment) =>
        new ReceiptIssueAutomaticallyCommandHandler(_w.Ledger, _w.Ledger, _w.Ledger, _w.Clock).Handle(new ReceiptIssueAutomaticallyCommand(invoice.InvoiceId, payment.PaymentTransactionId), default);

    [Fact, UnitCase("FN-052-03", "UTCID05", "N", Pre = "Invoice PAID by a verified PayOS transaction, no receipt yet", Input = "issue receipt automatically", Return = "1 receipt for the invoice")]
    public async Task FN052_03_UTCID05_IssuesReceipt()
    {
        var (invoice, payment) = Paid();

        await Issue(invoice, payment);

        Assert.Equal(invoice.InvoiceId, Assert.Single(_w.Ledger.Receipts).InvoiceId);
    }

    [Fact, UnitCase("FN-052-03", "UTCID06", "B", Pre = "Receipt already issued for the transaction", Input = "issue again (worker retry)", Return = "Still 1 receipt")]
    public async Task FN052_03_UTCID06_IssuedOncePerTransaction()
    {
        var (invoice, payment) = Paid();
        await Issue(invoice, payment);

        await Issue(invoice, payment);

        Assert.Single(_w.Ledger.Receipts);
    }

    [Fact, UnitCase("FN-052-03", "UTCID07", "A", Pre = "Checkout of the transaction not SUCCEEDED", Input = "issue receipt", Return = "No receipt", Exception = "BillingException 422 PAYMENT_NOT_VERIFIED")]
    public async Task FN052_03_UTCID07_UnverifiedPaymentGetsNoReceipt()
    {
        var (invoice, payment) = Paid(PaymentIntentStatus.PENDING);

        await Expect.Failure(() => Issue(invoice, payment), "PAYMENT_NOT_VERIFIED");
        Assert.Empty(_w.Ledger.Receipts);
    }
}
