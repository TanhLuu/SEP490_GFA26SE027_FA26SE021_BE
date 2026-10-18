using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Configuration;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.BillingPayment.Infrastructure.Finance;
public sealed class FinancialStore(BillingPaymentDbContext db) : IFinancialStore
{
    public Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct)
    { db.ChangeTracker.Clear(); return BillingTransactions.RunAsync(db, "billing-financial-request:"+key.ToString("D"), action, ct); }
    public Task LockInvoiceAsync(Guid id,CancellationToken ct)=>BillingTransactions.LockAsync(db,"billing-invoice:"+id.ToString("D"),ct);
    public Task<Invoice?> InvoiceAsync(Guid id,CancellationToken ct)=>db.Invoices.SingleOrDefaultAsync(x=>x.InvoiceId==id,ct);
    public Task<PaymentTransaction?> TransactionAsync(Guid id,CancellationToken ct)=>db.PaymentTransactions.SingleOrDefaultAsync(x=>x.PaymentTransactionId==id,ct);
    public async Task<IReadOnlyList<PaymentAttemptView>> PaymentAttemptsAsync(Guid invoiceId, CancellationToken ct) =>
        await (from intent in db.PaymentIntents.AsNoTracking()
               join channel in db.PaymentChannels.AsNoTracking() on intent.PaymentChannelId equals channel.PaymentChannelId
               where intent.InvoiceId == invoiceId
               orderby intent.CreatedAt descending, intent.PaymentIntentId
               select new PaymentAttemptView(intent.PaymentIntentId, intent.RequestedAmount, intent.Status, channel.ProviderCode,
                   intent.ProviderReference, intent.CreatedAt, intent.UpdatedAt,
                   db.PaymentTransactions.Where(t => t.PaymentIntentId == intent.PaymentIntentId && t.TransactionType == TransactionType.PAYMENT &&
                       t.Status == PaymentTransactionStatus.SUCCEEDED).Select(t => (DateTimeOffset?)t.OccurredAt).FirstOrDefault(), intent.ProviderStatus, intent.ProviderAmountPaid, intent.ExpiresAt, intent.ProviderSyncedAt, intent.ProviderDetails))
            .Take(200).ToListAsync(ct);

    public async Task<Page<PaymentTransaction>> TransactionsAsync(Guid invoiceId, int page, int size, CancellationToken ct)
    {
        var query = db.PaymentTransactions.AsNoTracking().Where(x => db.PaymentIntents.Any(i =>
            i.InvoiceId == invoiceId && i.PaymentIntentId == x.PaymentIntentId));
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.CreatedAt).ThenBy(x => x.PaymentTransactionId)
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new(items, page, size, total);
    }
    public Task<Receipt?> ReceiptAsync(Guid id,CancellationToken ct)=>db.Receipts.SingleOrDefaultAsync(x=>x.ReceiptId==id,ct);
    public Task<Receipt?> ReceiptByTransactionAsync(Guid id,CancellationToken ct)=>db.Receipts.SingleOrDefaultAsync(x=>x.PaymentTransactionId==id,ct);
    public async Task<IReadOnlyList<Receipt>> ReceiptsAsync(Guid id,CancellationToken ct)=>await db.Receipts.Where(x=>x.InvoiceId==id).OrderBy(x=>x.IssuedAt).ToListAsync(ct);
    public void Add(object entity)=>db.Add(entity);
    public async Task SaveAsync(CancellationToken ct)=>await db.SaveChangesAsync(ct);
}
