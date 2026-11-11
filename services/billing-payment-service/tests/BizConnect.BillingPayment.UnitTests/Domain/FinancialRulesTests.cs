using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Domain;

public sealed class FinancialRulesTests
{
    // FN-052-03 View issued receipts
    [Fact, UnitCase("FN-052-03", "UTCID03", "A", Pre = "Invoice ISSUED, nothing collected", Input = "issue an automatic receipt", Return = "No receipt",
        Exception = "BillingException RECEIPT_INVOICE_NOT_COLLECTED")]
    public void FN052_03_UTCID03_NoReceiptBeforeCollection()
    {
        var invoice = Make.Membership(Guid.NewGuid(), Guid.NewGuid());
        var payment = new PaymentTransaction
        {
            PaymentTransactionId = Guid.NewGuid(), PaymentIntentId = Guid.NewGuid(), TransactionType = TransactionType.PAYMENT,
            Status = PaymentTransactionStatus.SUCCEEDED, VerifiedAt = TestData.T0, Amount = 500000m
        };

        var error = Assert.Throws<BillingException>(() => FinancialRules.AutomaticReceipt(invoice, payment, invoice.InvoiceId, TestData.T0));

        Assert.Equal("RECEIPT_INVOICE_NOT_COLLECTED", error.Code);
    }
}
