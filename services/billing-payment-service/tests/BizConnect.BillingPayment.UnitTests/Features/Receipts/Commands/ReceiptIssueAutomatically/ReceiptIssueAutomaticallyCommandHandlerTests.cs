using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Features.Receipts.Commands.ReceiptIssueAutomatically;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Receipts.Commands.ReceiptIssueAutomatically;

/// <summary>
/// A receipt is issued once per verified PayOS payment of a fully paid invoice, and only while the booked payments add up to
/// exactly what the invoice says was paid.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ReceiptIssueAutomaticallyCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private PaymentTransaction Payment(Invoice invoice, PaymentIntentStatus intentStatus = PaymentIntentStatus.SUCCEEDED, PaymentTransactionStatus status = PaymentTransactionStatus.SUCCEEDED)
    {
        var intent = _w.Attempt(invoice, intentStatus);
        var payment = new PaymentTransaction
        {
            PaymentTransactionId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, PaymentIntentId = intent.PaymentIntentId, ProviderTransactionId = "PAYOS-" + Guid.NewGuid().ToString("N"),
            TransactionType = TransactionType.PAYMENT, Status = status, Amount = invoice.TotalAmount, OccurredAt = TestData.T0,
            VerifiedAt = status == PaymentTransactionStatus.SUCCEEDED ? TestData.T0 : null, CreatedAt = TestData.T0
        };
        _w.Ledger.AddTransaction(payment);
        return payment;
    }

    private Task<ReceiptView> Issue(Invoice invoice, Guid transaction) =>
        new ReceiptIssueAutomaticallyCommandHandler(_w.Ledger, _w.Ledger, _w.Ledger, _w.Clock).Handle(new ReceiptIssueAutomaticallyCommand(invoice.InvoiceId, transaction), default);

    private async Task Refused(Invoice invoice, Guid transaction, string code)
    {
        await Expect.Failure(() => Issue(invoice, transaction), code);
        Assert.Empty(_w.Ledger.Receipts);
        Assert.Equal(0, _w.Ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task IssuesReceiptForTheVerifiedPayment()
    {
        var invoice = _w.MemberInvoice(status: InvoiceStatus.PAID);
        var payment = Payment(invoice);

        var receipt = await Issue(invoice, payment.PaymentTransactionId);

        Assert.Equal(("RC-" + payment.PaymentTransactionId.ToString("N"), invoice.InvoiceId), (receipt.ReceiptNumber, receipt.InvoiceId));
        Assert.Single(_w.Ledger.Receipts);
        Assert.Equal(1, _w.Ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task SecondRunReturnsTheSameReceipt()
    {
        var invoice = _w.MemberInvoice(status: InvoiceStatus.PAID);
        var payment = Payment(invoice);
        var first = await Issue(invoice, payment.PaymentTransactionId);

        var again = await Issue(invoice, payment.PaymentTransactionId);

        Assert.Equal(first.ReceiptId, again.ReceiptId);
        Assert.Single(_w.Ledger.Receipts);
        Assert.Equal(1, _w.Ledger.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task InvoiceThatIsNotPaidGetsNoReceipt()
    {
        var invoice = _w.MemberInvoice();
        var payment = Payment(invoice);

        await Refused(invoice, payment.PaymentTransactionId, "RECEIPT_INVOICE_NOT_COLLECTED");
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task UnverifiedPaymentGetsNoReceipt()
    {
        var invoice = _w.MemberInvoice(status: InvoiceStatus.PAID);
        var payment = Payment(invoice, PaymentIntentStatus.PENDING, PaymentTransactionStatus.PENDING);

        await Refused(invoice, payment.PaymentTransactionId, "PAYMENT_NOT_VERIFIED");
    }
}
