using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Common;
using System.Data;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class FinanceWorkspaceStore(BillingPaymentDbContext db, TimeProvider? clock = null) : IFinanceWorkspaceStore
{
    public async Task<FinanceInvoicePage> ListAsync(FinanceInvoiceFilter filter, CancellationToken ct)
    {
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        // The Super Admin workspace lists only invoices an association pays to the platform.
        var query = db.Invoices.AsNoTracking().Where(i => i.PayeeType == PayeeType.PLATFORM);
        if (filter.TenantId is { } tenant)
            query = query.Where(i => i.TenantId == tenant);
        if (filter.SourceType is { } source)
            query = query.Where(i => i.SourceType == source);
        if (filter.Status is { } status)
            query = query.Where(i => i.Status == status);
        if (filter.OverdueOnly)
        {
            var now = (clock ?? TimeProvider.System).GetUtcNow();
            query = query.Where(i => i.Status == InvoiceStatus.ISSUED && i.DueAt < now && i.TotalAmount > i.PaidAmount);
        }
        if (filter.ExcludeOverdue)
        {
            var now = (clock ?? TimeProvider.System).GetUtcNow();
            query = query.Where(i => i.Status != InvoiceStatus.ISSUED || i.DueAt == null || i.DueAt >= now || i.TotalAmount <= i.PaidAmount);
        }
        if (filter.From is { } from && filter.To is { } to)
            query = filter.DateField switch
            {
                "PAID" => query.Where(i => i.PaidAt >= from && i.PaidAt < to),
                // Due dates: overdue and upcoming invoices on the overview.
                "DUE" => query.Where(i => i.DueAt >= from && i.DueAt < to),
                _ => query.Where(i => i.CreatedAt >= from && i.CreatedAt < to)
            };
        if (filter.Search is { } search)
        {
            var searchTenants = filter.SearchTenantIds?.ToArray() ?? [];
            var number = search.ToLowerInvariant();
            query = query.Where(i => searchTenants.Contains(i.TenantId) || i.InvoiceNumber.ToLower().Contains(number) || db.PaymentIntents.Any(p => p.InvoiceId == i.InvoiceId && p.ProviderReference != null && p.ProviderReference.Contains(search)) || db.PaymentTransactions.Any(t => t.InvoiceId == i.InvoiceId && t.ProviderTransactionId != null && t.ProviderTransactionId.Contains(search)));
        }
        // Totals apply to the whole filtered set, never just the displayed page or a multiplied invoice/transaction join.
        var summary = await query.GroupBy(_ => 1).Select(g => new FinanceSummary(g.Count(), g.Count(i => i.Status == InvoiceStatus.ISSUED), g.Count(i => i.Status == InvoiceStatus.PAID), g.Sum(i => i.Status == InvoiceStatus.ISSUED ? i.TotalAmount - i.PaidAmount : 0), g.Sum(i => i.Status == InvoiceStatus.PAID && i.PayeeType == PayeeType.PLATFORM ? i.PaidAmount : 0), g.Sum(i => i.Status == InvoiceStatus.PAID && i.PayeeType == PayeeType.TENANT ? i.PaidAmount : 0))).SingleOrDefaultAsync(ct) ?? new(0, 0, 0, 0, 0, 0);
        var invoices = await query.OrderByDescending(i => i.CreatedAt).ThenBy(i => i.InvoiceId).Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToArrayAsync(ct);
        var rows = invoices.Select(InvoiceUseCaseRules.View).ToArray();
        // Preserve visibility of historical orphan records from the old journal. Their owner is unknown,
        // so they are a separate global exception list, never assigned to a tenant or counted as invoice revenue.
        var unlinked = db.PaymentTransactions.AsNoTracking().Where(t => !db.Invoices.Any(i => i.InvoiceId == t.InvoiceId));
        var unlinkedCount = await unlinked.CountAsync(ct);
        var unlinkedRows = await unlinked.OrderByDescending(t => t.CreatedAt).ThenBy(t => t.PaymentTransactionId).Skip((filter.UnlinkedPage - 1) * filter.PageSize).Take(filter.PageSize).Select(t => new FinanceTransactionView(t.PaymentTransactionId, t.PaymentIntentId, t.ProviderTransactionId, t.TransactionType, t.Status, t.Amount, t.OccurredAt, t.VerifiedAt, t.CreatedAt)).ToArrayAsync(ct);
        await snapshot.CommitAsync(ct);
        return new(rows, filter.Page, filter.PageSize, summary.InvoiceCount, summary, new(unlinkedRows, filter.UnlinkedPage, filter.PageSize, unlinkedCount));
    }

    public async Task<FinanceInvoiceDetail?> DetailAsync(Guid id, CancellationToken ct)
    {
        var invoice = await db.Invoices.AsNoTracking().SingleOrDefaultAsync(i => i.InvoiceId == id && i.PayeeType == PayeeType.PLATFORM, ct);
        if (invoice is null)
            return null;
        var history = await db.InvoiceStatusHistories.AsNoTracking().Where(h => h.InvoiceId == id).OrderBy(h => h.ChangedAt).ThenBy(h => h.InvoiceStatusHistoryId).Select(h => new InvoiceHistoryView(h.InvoiceStatusHistoryId, h.FromStatus, h.ToStatus, h.Reason, h.ChangedByType, h.ChangedById, h.ChangedAt)).ToArrayAsync(ct);
        return new(new(InvoiceUseCaseRules.View(invoice), history), FinanceWorkspaceRules.CanCancel(invoice));
    }
}
