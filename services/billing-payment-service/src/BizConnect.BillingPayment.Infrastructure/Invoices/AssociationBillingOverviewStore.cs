using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Invoices;

/// <summary>Association receivables only; platform subscriptions are a separate payable account.</summary>
public sealed class AssociationBillingOverviewStore(BillingPaymentDbContext db) : IAssociationBillingOverviewStore
{
    public async Task<AssociationBillingOverview> ReadAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct)
    {
        var invoices = db.Invoices.AsNoTracking().Where(i => i.TenantId == tenantId &&
            i.PayerType == PayerType.COMPANY && i.PayeeType == PayeeType.TENANT && i.PayeeId == tenantId &&
            (i.SourceType == InvoiceSourceType.MEMBERSHIP_FEE || i.SourceType == InvoiceSourceType.EVENT_FEE));
        // Same recognized-revenue basis as AssociationRevenueStore: confirmed, fully paid invoices.
        var totals = await invoices.GroupBy(_ => 1).Select(g => new
        {
            Count = g.Count(),
            Paid = g.Count(i => i.Status == InvoiceStatus.PAID),
            Overdue = g.Count(i => i.Status == InvoiceStatus.ISSUED && i.DueAt < now && i.TotalAmount > i.PaidAmount),
            Collected = g.Sum(i => i.Status == InvoiceStatus.PAID && i.PaidAmount == i.TotalAmount ? i.PaidAmount : 0)
        }).SingleOrDefaultAsync(ct);
        var local = now.ToOffset(TimeSpan.FromHours(7));
        var first = new DateTimeOffset(local.Year, local.Month, 1, 0, 0, 0, TimeSpan.FromHours(7)).AddMonths(-5);
        var end = first.AddMonths(6).ToUniversalTime();
        var start = first.ToUniversalTime();
        var payments = await invoices.Where(i => i.Status == InvoiceStatus.PAID && i.PaidAmount == i.TotalAmount &&
                i.PaidAt >= start && i.PaidAt < end && i.PaidAt <= now)
            .GroupBy(i => new { Year = i.PaidAt!.Value.AddHours(7).Year, Month = i.PaidAt!.Value.AddHours(7).Month })
            .Select(g => new MonthlyCollection(g.Key.Year, g.Key.Month, g.Sum(i => i.PaidAmount))).ToArrayAsync(ct);
        var months = Enumerable.Range(0, 6).Select(offset =>
        {
            var month = first.AddMonths(offset);
            return payments.SingleOrDefault(p => p.Year == month.Year && p.Month == month.Month)
                ?? new MonthlyCollection(month.Year, month.Month, 0);
        }).ToArray();
        return new(totals?.Count ?? 0, totals?.Paid ?? 0, totals?.Overdue ?? 0,
            totals?.Collected ?? 0, now, months);
    }
}
