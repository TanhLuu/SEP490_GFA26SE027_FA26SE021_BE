using BizConnect.BillingPayment.Application.Features.Receipts.Commands.ReceiptIssueAutomatically;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Receipts.Commands.ReceiptIssueAutomatically;

public sealed class ReceiptIssueAutomaticallyCommandHandlerTests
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

    [Fact]
    public async Task IssuedOncePerTransaction()
    {
        var (invoice, payment) = Paid();
        await Issue(invoice, payment);

        await Issue(invoice, payment);

        Assert.Single(_w.Ledger.Receipts);
    }
}
