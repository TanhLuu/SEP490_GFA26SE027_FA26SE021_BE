using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.Features.Insights;
using System.Data;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class EngagementPaymentStore(BillingPaymentDbContext db) : IEngagementPaymentStore
{
    public async Task<EngagementPaymentFacts> ReadAsync(Guid tenant, Guid company, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var now = await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
        // Company pays this association only. Platform subscriptions and other tenants never contribute.
        var invoices = db.Invoices.AsNoTracking().Where(x => x.TenantId == tenant && x.PayerType == PayerType.COMPANY && x.PayerId == company && x.PayeeType == PayeeType.TENANT && x.PayeeId == tenant && (x.SourceType == InvoiceSourceType.MEMBERSHIP_FEE || x.SourceType == InvoiceSourceType.EVENT_FEE) && x.Status == InvoiceStatus.ISSUED && x.DueAt < now && x.TotalAmount > x.PaidAmount);
        var count = await invoices.CountAsync(ct);
        var oldest = await invoices.MinAsync(x => x.DueAt, ct);
        await tx.CommitAsync(ct);
        return new(tenant, company, now, count, oldest);
    }
}
