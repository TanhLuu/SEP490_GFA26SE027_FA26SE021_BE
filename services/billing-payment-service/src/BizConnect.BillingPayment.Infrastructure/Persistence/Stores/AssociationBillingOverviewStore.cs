using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.Features.AssociationBillingOverview;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
/// <summary>Association receivables only; platform subscriptions are a separate payable account.</summary>
public sealed class AssociationBillingOverviewStore(BillingPaymentDbContext db) : IAssociationBillingOverviewStore
{
    public async Task<AssociationBillingTotals?> TotalsAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct)
    {
        var invoices = db.Invoices.AsNoTracking().Where(i => i.TenantId == tenantId && i.PayerType == PayerType.COMPANY && i.PayeeType == PayeeType.TENANT && i.PayeeId == tenantId && (i.SourceType == InvoiceSourceType.MEMBERSHIP_FEE || i.SourceType == InvoiceSourceType.EVENT_FEE));
        // Same recognized-revenue basis as AssociationRevenueStore: confirmed, fully paid invoices.
        return await invoices.GroupBy(_ => 1).Select(g => new AssociationBillingTotals(g.Count(), g.Count(i => i.Status == InvoiceStatus.PAID), g.Count(i => i.Status == InvoiceStatus.ISSUED && i.DueAt < now && i.TotalAmount > i.PaidAmount), g.Sum(i => i.Status == InvoiceStatus.PAID && i.PaidAmount == i.TotalAmount ? i.PaidAmount : 0))).SingleOrDefaultAsync(ct);
    }

    public Task<decimal> RecordedRefundsAsync(Guid tenantId, CancellationToken ct) =>
        db.EventFeeRefunds.AsNoTracking().Where(r => r.TenantId == tenantId && r.Status == ExternalRefundStatus.CONFIRMED).SumAsync(r => r.Amount, ct);

    public async Task<MonthlyCollection[]> CollectionsAsync(Guid tenantId, DateTimeOffset now, DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        var invoices = db.Invoices.AsNoTracking().Where(i => i.TenantId == tenantId && i.PayerType == PayerType.COMPANY && i.PayeeType == PayeeType.TENANT && i.PayeeId == tenantId && (i.SourceType == InvoiceSourceType.MEMBERSHIP_FEE || i.SourceType == InvoiceSourceType.EVENT_FEE));
        return await invoices.Where(i => i.Status == InvoiceStatus.PAID && i.PaidAmount == i.TotalAmount && i.PaidAt >= start && i.PaidAt < end && i.PaidAt <= now).GroupBy(i => new { Year = i.PaidAt!.Value.AddHours(7).Year, Month = i.PaidAt!.Value.AddHours(7).Month }).Select(g => new MonthlyCollection(g.Key.Year, g.Key.Month, g.Sum(i => i.PaidAmount))).ToArrayAsync(ct);
    }
}
