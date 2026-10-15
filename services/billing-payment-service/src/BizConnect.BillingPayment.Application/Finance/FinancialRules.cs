using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
namespace BizConnect.BillingPayment.Application.Finance;
public static class FinancialRules
{
    public static void Payment(Invoice invoice, PaymentTransaction payment)
    {
        BillingActor.Require(payment.TransactionType == TransactionType.PAYMENT && payment.Status == PaymentTransactionStatus.SUCCEEDED &&
            payment.PaymentIntentId is not null && payment.VerifiedAt is not null && payment.Amount > 0, 422, "PAYMENT_NOT_VERIFIED");
    }
    public static ReceiptView View(Receipt r) => new(r.ReceiptId,r.InvoiceId,r.PaymentTransactionId,r.ReceiptNumber,r.IssuedAt,r.ObjectKey);
}
