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
    public Task LockProviderAsync(string id,CancellationToken ct)=>BillingTransactions.LockAsync(db,"billing-momo-transaction:"+id,ct);
    public Task<Invoice?> InvoiceAsync(Guid id,CancellationToken ct)=>db.Invoices.SingleOrDefaultAsync(x=>x.InvoiceId==id,ct);
    public Task<PaymentTransaction?> TransactionAsync(Guid id,CancellationToken ct)=>db.PaymentTransactions.SingleOrDefaultAsync(x=>x.PaymentTransactionId==id,ct);
    public Task<PaymentTransaction?> ProviderTransactionAsync(string id,CancellationToken ct)=>db.PaymentTransactions.SingleOrDefaultAsync(x=>x.ProviderTransactionId==id,ct);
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
    public Task<Refund?> RefundAsync(Guid id,CancellationToken ct)=>db.Refunds.SingleOrDefaultAsync(x=>x.RefundId==id,ct);
    public async Task<IReadOnlyList<Refund>> RefundsAsync(Guid id,CancellationToken ct)=>await db.Refunds.Where(x=>x.InvoiceId==id).OrderBy(x=>x.RequestedAt).ToListAsync(ct);
    public Task<decimal> ReservedAsync(Guid id,Guid? except,CancellationToken ct)=>db.Refunds.Where(x=>x.OriginalTransactionId==id &&
        (!except.HasValue || x.RefundId!=except) && x.Status!=RefundStatus.REJECTED && x.Status!=RefundStatus.FAILED).SumAsync(x=>x.Amount,ct);
    public Task<decimal> RefundedAsync(Guid id,CancellationToken ct)=>db.Refunds.Where(x=>x.InvoiceId==id && x.Status==RefundStatus.SUCCEEDED).SumAsync(x=>x.Amount,ct);
    public Task<ReconciliationBatch?> BatchAsync(Guid id,CancellationToken ct)=>db.Set<ReconciliationBatch>().SingleOrDefaultAsync(x=>x.ReconciliationBatchId==id,ct);
    public async Task<IReadOnlyList<ReconciliationItem>> ItemsAsync(Guid id,CancellationToken ct)=>await db.ReconciliationItems.Where(x=>x.ReconciliationBatchId==id).OrderBy(x=>x.ReconciliationItemId).ToListAsync(ct);
    public async Task<IReadOnlyList<PaymentIntent>> IntentsAsync(DateTimeOffset start,DateTimeOffset end,CancellationToken ct)=>
        await db.PaymentIntents.AsNoTracking().Where(x=>x.CreatedAt>=start && x.CreatedAt<end).OrderBy(x=>x.CreatedAt).Take(501).ToListAsync(ct);
    public Task<PaymentTransaction?> PaymentAsync(Guid id,CancellationToken ct)=>db.PaymentTransactions.SingleOrDefaultAsync(x=>x.PaymentIntentId==id &&
        x.TransactionType==TransactionType.PAYMENT && x.Status==PaymentTransactionStatus.SUCCEEDED,ct);
    public void Add(object entity)=>db.Add(entity);
    public async Task SaveAsync(CancellationToken ct)=>await db.SaveChangesAsync(ct);
}
