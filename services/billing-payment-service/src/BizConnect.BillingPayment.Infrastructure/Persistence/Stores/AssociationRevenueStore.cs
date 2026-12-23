using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.Features.AssociationRevenue;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class AssociationRevenueStore(BillingPaymentDbContext db) : IAssociationRevenueStore
{
    public async Task<(RevenueTotals Totals, Page<AssociationRevenueRow> Associations)> ReadAsync(DateTimeOffset start, DateTimeOffset end, Guid? tenant, int page, int pageSize, CancellationToken ct)
    {
        var invoices = db.Invoices.AsNoTracking().Where(i => i.Status == InvoiceStatus.PAID && i.PaidAmount == i.TotalAmount && i.PaidAt >= start && i.PaidAt < end && i.PayerType == PayerType.COMPANY && i.PayeeType == PayeeType.TENANT && i.PayeeId == i.TenantId && (i.SourceType == InvoiceSourceType.MEMBERSHIP_FEE || i.SourceType == InvoiceSourceType.EVENT_FEE));
        if (tenant is not null)
            invoices = invoices.Where(i => i.TenantId == tenant);
        var totals = await invoices.GroupBy(_ => 1).Select(g => new RevenueTotals(g.Sum(i => i.SourceType == InvoiceSourceType.MEMBERSHIP_FEE ? i.PaidAmount : 0), g.Sum(i => i.SourceType == InvoiceSourceType.EVENT_FEE ? i.PaidAmount : 0), g.Count(), 0)).SingleOrDefaultAsync(ct) ?? new RevenueTotals(0, 0, 0);
        // Counted with the invoice's own period, whatever day the refund was recorded; withdrawn statements do not count.
        var refunds = invoices.Join(db.EventFeeRefunds.AsNoTracking().Where(r => r.Status == ExternalRefundStatus.CONFIRMED), i => i.InvoiceId, r => r.InvoiceId, (i, r) => new { i.TenantId, r.Amount });
        totals = totals with { RecordedRefunds = await refunds.SumAsync(r => r.Amount, ct) };
        var groups = invoices.GroupBy(i => i.TenantId).Select(g => new { TenantId = g.Key, MembershipRevenue = g.Sum(i => i.SourceType == InvoiceSourceType.MEMBERSHIP_FEE ? i.PaidAmount : 0), EventRevenue = g.Sum(i => i.SourceType == InvoiceSourceType.EVENT_FEE ? i.PaidAmount : 0), InvoiceCount = g.Count(), LastPaidAt = g.Max(i => i.PaidAt) });
        var count = await groups.CountAsync(ct);
        var rows = await groups.OrderByDescending(g => g.MembershipRevenue + g.EventRevenue).ThenBy(g => g.TenantId).Skip((page - 1) * pageSize).Take(pageSize).Select(g => new AssociationRevenueRow(g.TenantId, g.MembershipRevenue, g.EventRevenue, g.InvoiceCount, g.LastPaidAt, 0)).ToArrayAsync(ct);
        var shown = rows.Select(r => r.TenantId).ToArray();
        var returned = await refunds.Where(r => shown.Contains(r.TenantId)).GroupBy(r => r.TenantId).Select(g => new { g.Key, Amount = g.Sum(r => r.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Amount, ct);
        rows = rows.Select(r => r with { RecordedRefunds = returned.GetValueOrDefault(r.TenantId) }).ToArray();
        return (totals, new(rows, page, pageSize, count));
    }
}
