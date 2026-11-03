using BizConnect.BillingPayment.Application.Features.Receipts;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class AutomaticReceiptStore(BillingPaymentDbContext db) : IAutomaticReceiptStore
{
    public Task<AutomaticReceiptCandidate[]> CandidatesAsync(Guid[] skip, CancellationToken ct) => (
        from payment in db.PaymentTransactions.AsNoTracking()join intent in db.PaymentIntents.AsNoTracking()on payment.PaymentIntentId equals intent.PaymentIntentId
        join invoice in db.Invoices.AsNoTracking()on intent.InvoiceId equals invoice.InvoiceId
        where payment.TransactionType == TransactionType.PAYMENT && payment.Status == PaymentTransactionStatus.SUCCEEDED && payment.VerifiedAt != null && payment.Amount > 0 && intent.Status == PaymentIntentStatus.SUCCEEDED && invoice.Status == InvoiceStatus.PAID && invoice.PaidAmount == invoice.TotalAmount && db.PaymentAllocations.Any(a => a.InvoiceId == invoice.InvoiceId && a.PaymentTransactionId == payment.PaymentTransactionId && a.AllocatedAmount == payment.Amount) && !db.Receipts.Any(r => r.PaymentTransactionId == payment.PaymentTransactionId) && !skip.Contains(payment.PaymentTransactionId)orderby payment.CreatedAt, payment.PaymentTransactionId
        select new AutomaticReceiptCandidate(invoice.InvoiceId, payment.PaymentTransactionId)).Take(50).ToArrayAsync(ct);
}
