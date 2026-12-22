using BizConnect.BillingPayment.Application.Features.TenantLifecycle;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class TenantLifecycleStore(BillingPaymentDbContext db) : ITenantLifecycleStore
{
    public Task<int> PendingInvoicesAsync(Guid tenant, CancellationToken ct) =>
        db.Invoices.AsNoTracking().CountAsync(i => i.TenantId == tenant && i.Status == InvoiceStatus.ISSUED, ct);

    public Task<int> CountUnreconciledAsync(Guid tenant, CancellationToken ct) => Unreconciled(tenant).CountAsync(ct);

    public async Task<IReadOnlyList<UnreconciledPayment>> UnreconciledAsync(Guid tenant, CancellationToken ct) =>
        await Unreconciled(tenant).OrderBy(x => x.Intent.CreatedAt).Take(200)
            .Select(x => new UnreconciledPayment(x.Intent.PaymentIntentId, x.Invoice.InvoiceId, x.Invoice.InvoiceNumber, x.Invoice.SourceType, x.Invoice.Status,
                x.Intent.ProviderAmountPaid!.Value, x.Intent.ProviderReference, x.Intent.ProviderSyncedAt)).ToArrayAsync(ct);

    private sealed class Row
    {
        public required PaymentIntent Intent { get; init; }
        public required Invoice Invoice { get; init; }
    }

    private IQueryable<Row> Unreconciled(Guid tenant) =>
        from intent in db.PaymentIntents.AsNoTracking()
        join invoice in db.Invoices.AsNoTracking() on intent.InvoiceId equals invoice.InvoiceId
        where invoice.TenantId == tenant && intent.ProviderAmountPaid > 0 && intent.Status != PaymentIntentStatus.SUCCEEDED
            && !db.InvoiceStatusHistories.Any(h => h.InvoiceId == invoice.InvoiceId && h.Reason != null
                && h.Reason.StartsWith(PaymentReconciliation.Prefix + " [" + intent.PaymentIntentId.ToString() + "]"))
        select new Row { Intent = intent, Invoice = invoice };

    public Task<T> InInvoiceLockAsync<T>(Guid invoice, Func<Task<T>> operation, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        return BillingTransactions.RunAsync(db, $"billing-invoice:{invoice:D}", operation, ct);
    }

    public void Add(InvoiceStatusHistory history) => db.InvoiceStatusHistories.Add(history);
    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
