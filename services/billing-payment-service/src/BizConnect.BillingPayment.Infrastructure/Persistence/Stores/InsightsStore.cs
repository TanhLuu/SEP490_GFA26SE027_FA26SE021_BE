using System.Data;
using BizConnect.BillingPayment.Application.Features.Insights;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class InsightsStore(BillingPaymentDbContext db) : IInsightsStore
{
    public async Task<T> InSnapshotAsync<T>(Func<DateTimeOffset, CancellationToken, Task<T>> work, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var captured = await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
        var result = await work(captured, ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public Task<int> StatusCountAsync(Guid tenant, InvoiceStatus status, CancellationToken ct) => db.Invoices.CountAsync(x => x.TenantId == tenant && x.Status == status, ct);
    // Sum successful verified allocations, not invoice face values or provider intent.
    public Task<decimal?> CollectedAsync(Guid tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct) => (
        from a in db.PaymentAllocations
        join t in db.PaymentTransactions on a.PaymentTransactionId equals t.PaymentTransactionId
        join i in db.Invoices on a.InvoiceId equals i.InvoiceId
        where i.TenantId == tenant && t.TransactionType == TransactionType.PAYMENT && t.Status == PaymentTransactionStatus.SUCCEEDED && t.VerifiedAt != null && t.VerifiedAt >= start && t.VerifiedAt < end
        select a.AllocatedAmount).GroupBy(_ => 1).Select(g => (decimal? )g.Sum()).SingleOrDefaultAsync(ct);
    public Task<InvoiceStatusHistory[]> HistoryAsync(Guid tenant, Guid? after, int size, CancellationToken ct) => (
        from h in db.InvoiceStatusHistories.AsNoTracking()join i in db.Invoices on h.InvoiceId equals i.InvoiceId
        where i.TenantId == tenant && (after == null || h.InvoiceStatusHistoryId.CompareTo(after.Value) > 0)orderby h.InvoiceStatusHistoryId
        select h).Take(size + 1).ToArrayAsync(ct);
}
