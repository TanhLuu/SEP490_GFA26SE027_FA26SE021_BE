using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Invoices;

public sealed class AssociationRevenueStore(BillingPaymentDbContext db) : IAssociationRevenueStore
{
    public async Task<(RevenueTotals Totals, Page<AssociationRevenueRow> Associations)> ReadAsync(DateTimeOffset start, DateTimeOffset end, Guid? tenant, int page, int pageSize, CancellationToken ct)
    {
        var invoices = db.Invoices.AsNoTracking().Where(i => i.Status == InvoiceStatus.PAID && i.PaidAmount == i.TotalAmount
            && i.PaidAt >= start && i.PaidAt < end && i.PayerType == PayerType.COMPANY && i.PayeeType == PayeeType.TENANT && i.PayeeId == i.TenantId
            && (i.SourceType == InvoiceSourceType.MEMBERSHIP_FEE || i.SourceType == InvoiceSourceType.EVENT_FEE));
        if (tenant is not null) invoices = invoices.Where(i => i.TenantId == tenant);
        var totals = await invoices.GroupBy(_ => 1).Select(g => new RevenueTotals(
            g.Sum(i => i.SourceType == InvoiceSourceType.MEMBERSHIP_FEE ? i.PaidAmount : 0),
            g.Sum(i => i.SourceType == InvoiceSourceType.EVENT_FEE ? i.PaidAmount : 0), g.Count())).SingleOrDefaultAsync(ct)
            ?? new RevenueTotals(0, 0, 0);
        var groups = invoices.GroupBy(i => i.TenantId).Select(g => new { TenantId = g.Key,
            MembershipRevenue = g.Sum(i => i.SourceType == InvoiceSourceType.MEMBERSHIP_FEE ? i.PaidAmount : 0),
            EventRevenue = g.Sum(i => i.SourceType == InvoiceSourceType.EVENT_FEE ? i.PaidAmount : 0), InvoiceCount = g.Count(), LastPaidAt = g.Max(i => i.PaidAt) });
        var count = await groups.CountAsync(ct);
        var rows = await groups.OrderByDescending(g => g.MembershipRevenue + g.EventRevenue).ThenBy(g => g.TenantId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(g => new AssociationRevenueRow(g.TenantId, g.MembershipRevenue, g.EventRevenue, g.InvoiceCount, g.LastPaidAt)).ToArrayAsync(ct);
        return (totals, new(rows, page, pageSize, count));
    }
}
