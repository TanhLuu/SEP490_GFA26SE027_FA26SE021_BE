using System.Data;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Finance;

public sealed class FinanceWorkspaceStore(BillingPaymentDbContext db) : IFinanceWorkspaceStore
{
    public async Task<FinanceInvoicePage> ListAsync(FinanceInvoiceFilter filter, CancellationToken ct)
    {
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var query = db.Invoices.AsNoTracking();
        if (filter.TenantId is { } tenant) query = query.Where(i => i.TenantId == tenant);
        if (filter.SourceType is { } source) query = query.Where(i => i.SourceType == source);
        if (filter.Status is { } status) query = query.Where(i => i.Status == status);
        if (filter.From is { } from && filter.To is { } to)
            query = filter.DateField == "PAID" ? query.Where(i => i.PaidAt >= from && i.PaidAt < to)
                : query.Where(i => i.CreatedAt >= from && i.CreatedAt < to);
        if (filter.Search is { } search)
            query = query.Where(i => i.InvoiceNumber.Contains(search) || db.PaymentIntents.Any(p => p.InvoiceId == i.InvoiceId &&
                (p.ProviderReference != null && p.ProviderReference.Contains(search) || db.PaymentTransactions.Any(t =>
                    t.PaymentIntentId == p.PaymentIntentId && t.ProviderTransactionId != null && t.ProviderTransactionId.Contains(search)))));
        // Totals apply to the whole filtered set, never just the displayed page or a multiplied invoice/transaction join.
        var summary = await query.GroupBy(_ => 1).Select(g => new FinanceSummary(g.Count(),
            g.Count(i => i.Status == InvoiceStatus.ISSUED), g.Count(i => i.Status == InvoiceStatus.PAID),
            g.Sum(i => i.Status == InvoiceStatus.ISSUED ? i.TotalAmount - i.PaidAmount : 0),
            g.Sum(i => i.Status == InvoiceStatus.PAID && i.PayeeType == PayeeType.PLATFORM ? i.PaidAmount : 0),
            g.Sum(i => i.Status == InvoiceStatus.PAID && i.PayeeType == PayeeType.TENANT ? i.PaidAmount : 0)))
            .SingleOrDefaultAsync(ct) ?? new(0, 0, 0, 0, 0, 0);
        var records = await query.OrderByDescending(i => i.CreatedAt).ThenBy(i => i.InvoiceId)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).Select(i => new
            {
                Invoice = i,
                Attempts = db.PaymentIntents.Count(p => p.InvoiceId == i.InvoiceId),
                Verified = db.PaymentTransactions.Count(t => t.Status == PaymentTransactionStatus.SUCCEEDED && t.VerifiedAt != null &&
                    t.TransactionType == TransactionType.PAYMENT && db.PaymentIntents.Any(p => p.InvoiceId == i.InvoiceId && p.PaymentIntentId == t.PaymentIntentId)),
                Latest = db.PaymentIntents.Where(p => p.InvoiceId == i.InvoiceId).OrderByDescending(p => p.CreatedAt)
                    .ThenBy(p => p.PaymentIntentId).Select(p => (PaymentIntentStatus?)p.Status).FirstOrDefault()
            }).ToArrayAsync(ct);
        var rows = records.Select(r => new FinanceInvoiceRow(InvoiceService.View(r.Invoice), r.Invoice.CreatedAt,
            FinanceWorkspaceService.Remaining(r.Invoice), r.Attempts, r.Verified, r.Latest, FinanceWorkspaceService.CanCancel(r.Invoice))).ToArray();
        // Preserve visibility of historical orphan records from the old journal. Their owner is unknown,
        // so they are a separate global exception list, never assigned to a tenant or counted as invoice revenue.
        var unlinked = db.PaymentTransactions.AsNoTracking().Where(t => !db.PaymentIntents.Any(p =>
            p.PaymentIntentId == t.PaymentIntentId && db.Invoices.Any(i => i.InvoiceId == p.InvoiceId)));
        var unlinkedCount = await unlinked.CountAsync(ct);
        var unlinkedRows = await unlinked.OrderByDescending(t => t.CreatedAt).ThenBy(t => t.PaymentTransactionId)
            .Skip((filter.UnlinkedPage - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(t => new FinanceTransactionView(t.PaymentTransactionId, t.PaymentIntentId, t.ProviderTransactionId,
                t.TransactionType, t.Status, t.Amount, t.OccurredAt, t.VerifiedAt, t.CreatedAt)).ToArrayAsync(ct);
        await snapshot.CommitAsync(ct);
        return new(rows, filter.Page, filter.PageSize, summary.InvoiceCount, summary,
            new(unlinkedRows, filter.UnlinkedPage, filter.PageSize, unlinkedCount));
    }

    public async Task<FinanceInvoiceDetail?> DetailAsync(Guid id, int attemptPage, int transactionPage, int pageSize, CancellationToken ct)
    {
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var invoice = await db.Invoices.AsNoTracking().SingleOrDefaultAsync(i => i.InvoiceId == id, ct);
        if (invoice is null) return null;
        var lines = await db.InvoiceLines.AsNoTracking().Where(l => l.InvoiceId == id).OrderBy(l => l.InvoiceLineId)
            .Select(l => new InvoiceLineView(l.InvoiceLineId, l.DescriptionSnapshot, l.Quantity, l.UnitPrice, l.Amount, l.SourceType, l.SourceId)).ToArrayAsync(ct);
        var history = await db.InvoiceStatusHistories.AsNoTracking().Where(h => h.InvoiceId == id).OrderBy(h => h.ChangedAt).ThenBy(h => h.InvoiceStatusHistoryId)
            .Select(h => new InvoiceHistoryView(h.InvoiceStatusHistoryId, h.FromStatus, h.ToStatus, h.Reason, h.ChangedByType, h.ChangedById, h.ChangedAt)).ToArrayAsync(ct);
        var attemptsQuery = from intent in db.PaymentIntents.AsNoTracking()
                            join channel in db.PaymentChannels.AsNoTracking() on intent.PaymentChannelId equals channel.PaymentChannelId
                            where intent.InvoiceId == id
                            select new { Intent = intent, Provider = channel.ProviderCode };
        var attemptCount = await attemptsQuery.CountAsync(ct);
        var attempts = await attemptsQuery.OrderByDescending(p => p.Intent.CreatedAt).ThenBy(p => p.Intent.PaymentIntentId)
            .Skip((attemptPage - 1) * pageSize).Take(pageSize)
            .Select(p => new PaymentAttemptView(p.Intent.PaymentIntentId, p.Intent.RequestedAmount, p.Intent.Status, p.Provider,
                p.Intent.ProviderReference, p.Intent.CreatedAt, p.Intent.UpdatedAt,
                db.PaymentTransactions.Where(t => t.PaymentIntentId == p.Intent.PaymentIntentId && t.Status == PaymentTransactionStatus.SUCCEEDED)
                    .Select(t => t.OccurredAt).FirstOrDefault(), p.Intent.ProviderStatus, p.Intent.ProviderAmountPaid,
                p.Intent.ExpiresAt, p.Intent.ProviderSyncedAt, p.Intent.ProviderDetails)).ToArrayAsync(ct);
        var transactionsQuery = db.PaymentTransactions.AsNoTracking().Where(t => db.PaymentIntents.Any(p => p.InvoiceId == id && p.PaymentIntentId == t.PaymentIntentId));
        var transactionCount = await transactionsQuery.CountAsync(ct);
        var transactions = await transactionsQuery.OrderByDescending(t => t.CreatedAt).ThenBy(t => t.PaymentTransactionId)
            .Skip((transactionPage - 1) * pageSize).Take(pageSize)
            .Select(t => new FinanceTransactionView(t.PaymentTransactionId, t.PaymentIntentId, t.ProviderTransactionId,
                t.TransactionType, t.Status, t.Amount, t.OccurredAt, t.VerifiedAt, t.CreatedAt)).ToArrayAsync(ct);
        var receipts = await db.Receipts.AsNoTracking().Where(r => r.InvoiceId == id).OrderBy(r => r.IssuedAt).ThenBy(r => r.ReceiptId)
            .Select(r => new ReceiptView(r.ReceiptId, r.InvoiceId, r.PaymentTransactionId, r.ReceiptNumber, r.IssuedAt, r.ObjectKey)).ToArrayAsync(ct);
        await snapshot.CommitAsync(ct);
        var attemptViews = attempts.Select(a => new FinanceAttemptView(a, a.Provider == PaymentProvider.PAYOS &&
            a.Status != PaymentIntentStatus.SUCCEEDED && a.ProviderReference is { Length: >= 1 and <= 16 } reference && reference.All(char.IsAsciiDigit))).ToArray();
        return new(new(InvoiceService.View(invoice), lines, history), invoice.CreatedAt, FinanceWorkspaceService.Remaining(invoice),
            FinanceWorkspaceService.CanCancel(invoice), new(attemptViews, attemptPage, pageSize, attemptCount),
            new(transactions, transactionPage, pageSize, transactionCount), receipts);
    }
}
