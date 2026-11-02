using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
public static class FinancialRules
{
    public static void Payment(PaymentTransaction payment)
    {
        BillingActor.Require(payment.TransactionType == TransactionType.PAYMENT && payment.Status == PaymentTransactionStatus.SUCCEEDED && payment.PaymentIntentId is not null && payment.VerifiedAt is not null && payment.Amount > 0, 422, "PAYMENT_NOT_VERIFIED");
    }

    public static Receipt AutomaticReceipt(Invoice invoice, PaymentTransaction payment, Guid intentInvoiceId, DateTimeOffset issuedAt)
    {
        Payment(payment);
        BillingActor.Require(intentInvoiceId == invoice.InvoiceId, 409, "PAYMENT_INVOICE_MISMATCH");
        BillingActor.Require(invoice.Status == InvoiceStatus.PAID && invoice.PaidAmount == invoice.TotalAmount && invoice.PaidAmount > 0 && payment.Amount <= invoice.PaidAmount, 422, "RECEIPT_INVOICE_NOT_COLLECTED");
        return new Receipt
        {
            ReceiptId = Guid.NewGuid(),
            InvoiceId = invoice.InvoiceId,
            PaymentTransactionId = payment.PaymentTransactionId,
            ReceiptNumber = "RC-" + payment.PaymentTransactionId.ToString("N"),
            IssuedAt = issuedAt
        };
    }

    public static ReceiptView View(Receipt r) => new(r.ReceiptId, r.InvoiceId, r.PaymentTransactionId, r.ReceiptNumber, r.IssuedAt);
}
