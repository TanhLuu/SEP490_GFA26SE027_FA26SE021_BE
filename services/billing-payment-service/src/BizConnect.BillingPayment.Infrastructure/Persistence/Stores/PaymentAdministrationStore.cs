using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.Features.PaymentAdministration;
using BizConnect.BillingPayment.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class PaymentAdministrationStore(BillingPaymentDbContext db) : IPaymentAdministrationStore
{
    public async Task<Page<TransactionLogRow>> TransactionsAsync(PaymentReportFilter filter, CancellationToken ct)
    {
        var query =
            from t in db.PaymentTransactions.AsNoTracking()join p in db.PaymentIntents.AsNoTracking()on t.PaymentIntentId equals p.PaymentIntentId into payments
            from p in payments.DefaultIfEmpty()join i in db.Invoices.AsNoTracking()on p.InvoiceId equals i.InvoiceId into invoices
            from i in invoices.DefaultIfEmpty()
            where t.CreatedAt >= filter.From && t.CreatedAt < filter.To
            select new
            {
                Transaction = t,
                Invoice = i
            };
        if (filter.TenantId is { } tenant)
            query = query.Where(x => x.Invoice != null && x.Invoice.TenantId == tenant);
        if (filter.SourceType is { } source)
            query = query.Where(x => x.Invoice != null && x.Invoice.SourceType == source);
        if (filter.Status is { } status)
            query = query.Where(x => x.Transaction.Status == status);
        var count = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.Transaction.CreatedAt).ThenBy(x => x.Transaction.PaymentTransactionId).Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).Select(x => new TransactionLogRow(x.Transaction.PaymentTransactionId, x.Invoice == null ? null : x.Invoice.InvoiceId, x.Invoice == null ? null : x.Invoice.InvoiceNumber, x.Invoice == null ? null : x.Invoice.TenantId, x.Invoice == null ? null : x.Invoice.SourceType, x.Transaction.TransactionType, x.Transaction.Status, x.Transaction.Amount, x.Transaction.OccurredAt, x.Transaction.VerifiedAt, x.Transaction.CreatedAt)).ToArrayAsync(ct);
        return new(rows, filter.Page, filter.PageSize, count);
    }
}
