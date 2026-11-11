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

    /// <summary>Paid member invoice with its verified PayOS transaction.</summary>
    private (Invoice Invoice, PaymentTransaction Payment) Paid(PaymentIntentStatus intentStatus = PaymentIntentStatus.SUCCEEDED)
    {
        var invoice = _w.MemberInvoice(status: InvoiceStatus.PAID);
        var intent = _w.Attempt(invoice, intentStatus);
        var payment = new PaymentTransaction
        {
            PaymentTransactionId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, PaymentIntentId = intent.PaymentIntentId, ProviderTransactionId = "PAYOS-REF001", TransactionType = TransactionType.PAYMENT,
            Status = PaymentTransactionStatus.SUCCEEDED, Amount = invoice.TotalAmount, OccurredAt = TestData.T0, VerifiedAt = TestData.T0, CreatedAt = TestData.T0
        };
        _w.Ledger.AddTransaction(payment);
        return (invoice, payment);
    }

    private Task Issue(Invoice invoice, PaymentTransaction payment) =>
        new ReceiptIssueAutomaticallyCommandHandler(_w.Ledger, _w.Ledger, _w.Ledger, _w.Clock).Handle(new ReceiptIssueAutomaticallyCommand(invoice.InvoiceId, payment.PaymentTransactionId), default);

    [Fact, UnitCase("FN-052-03", "UTCID04", "B", Pre = "Receipt already issued for the transaction", Input = "issue again (worker retry)", Return = "Still 1 receipt")]
    public async Task FN052_03_UTCID04_IssuedOncePerTransaction()
    {
        var (invoice, payment) = Paid();
        await Issue(invoice, payment);

        await Issue(invoice, payment);

        Assert.Single(_w.Ledger.Receipts);
    }

}
