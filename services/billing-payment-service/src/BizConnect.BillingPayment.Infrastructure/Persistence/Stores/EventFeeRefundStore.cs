using BizConnect.BillingPayment.Application.Features.EventFeeRefunds;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class EventFeeRefundStore(BillingPaymentDbContext db) : IEventFeeRefundStore
{
    public async Task<IReadOnlyList<EventFeeRefund>> ConfirmedAsync(IReadOnlyCollection<Guid> invoices, CancellationToken ct) =>
        await db.EventFeeRefunds.AsNoTracking().Where(r => invoices.Contains(r.InvoiceId) && r.Status == ExternalRefundStatus.CONFIRMED).ToArrayAsync(ct);

    public Task<EventFeeRefund?> ConfirmedForUpdateAsync(Guid invoice, CancellationToken ct) =>
        db.EventFeeRefunds.SingleOrDefaultAsync(r => r.InvoiceId == invoice && r.Status == ExternalRefundStatus.CONFIRMED, ct);

    public async Task<IReadOnlyList<EventFeeRefund>> HistoryAsync(Guid invoice, CancellationToken ct) =>
        await db.EventFeeRefunds.AsNoTracking().Where(r => r.InvoiceId == invoice).OrderByDescending(r => r.ConfirmedAt).ThenByDescending(r => r.EventFeeRefundId).ToArrayAsync(ct);

    public async Task<IReadOnlyList<Invoice>> EventFeeInvoicesAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct) =>
        await db.Invoices.AsNoTracking().Where(i => i.TenantId == tenant && i.SourceType == InvoiceSourceType.EVENT_FEE && registrations.Contains(i.SourceId)).ToArrayAsync(ct);

    public Task<T> InInvoiceLockAsync<T>(Guid invoice, Func<Task<T>> operation, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        return BillingTransactions.RunAsync(db, $"billing-invoice:{invoice:D}", operation, ct);
    }

    public void Add(EventFeeRefund refund) => db.EventFeeRefunds.Add(refund);
    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
