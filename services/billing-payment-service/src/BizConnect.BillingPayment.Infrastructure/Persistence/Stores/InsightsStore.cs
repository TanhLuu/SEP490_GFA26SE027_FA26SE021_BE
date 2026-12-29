using BizConnect.BillingPayment.Application.Features.Insights;
using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class InsightsStore(BillingPaymentDbContext db) : IInsightsStore
{
    public Task<InvoiceStatusHistory[]> HistoryAsync(Guid tenant, Guid? after, int size, CancellationToken ct) => (
        from h in db.InvoiceStatusHistories.AsNoTracking()join i in db.Invoices on h.InvoiceId equals i.InvoiceId
        where i.TenantId == tenant && (after == null || h.InvoiceStatusHistoryId.CompareTo(after.Value) > 0)orderby h.InvoiceStatusHistoryId
        select h).Take(size + 1).ToArrayAsync(ct);
    public Task<PayoutAccount[]> PayoutReviewsAsync(Guid tenant, Guid? after, int size, CancellationToken ct) => db.PayoutAccounts.AsNoTracking()
        .Where(a => a.TenantId == tenant && a.SubmittedAt != null && (after == null || a.PayoutAccountId.CompareTo(after.Value) > 0))
        .OrderBy(a => a.PayoutAccountId).Take(size + 1).ToArrayAsync(ct);
}
