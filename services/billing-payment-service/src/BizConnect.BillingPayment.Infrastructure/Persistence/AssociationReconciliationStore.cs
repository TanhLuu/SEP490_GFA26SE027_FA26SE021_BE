using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;

namespace BizConnect.BillingPayment.Infrastructure.Persistence;

public sealed class AssociationPaymentSynchronization(PaymentService payments) : IAssociationPaymentSynchronization
{
    public async Task SynchronizeAsync(Guid tenantId, Guid intentId, CancellationToken ct)
    {
        using var scope = TenantData.ForTenant(tenantId);
        await payments.SynchronizeKnownAsync(intentId, ct);
    }
}
public sealed class AssociationReconciliationStore(BillingPaymentDbContext db) : IAssociationReconciliationStore
{
    private IQueryable<Invoice> Invoices(Guid tenant) => db.Invoices.AsNoTracking()
        .Where(x => x.TenantId == tenant && x.PayeeType == PayeeType.TENANT && x.PayeeId == tenant);
    private IQueryable<PaymentIntent> PayOsAttempts(Guid tenant, Guid[] invoiceIds) =>
        from intent in db.PaymentIntents.AsNoTracking()
        join channel in db.PaymentChannels.AsNoTracking() on intent.PaymentChannelId equals channel.PaymentChannelId
        join invoice in Invoices(tenant) on intent.InvoiceId equals invoice.InvoiceId
        where invoiceIds.Contains(invoice.InvoiceId) && channel.ProviderCode == PaymentProvider.PAYOS && intent.ProviderReference != null
        select intent;

    private async Task<IReadOnlyList<AssociationReconciliationRow>> RowsAsync(Guid tenant, Invoice[] invoices, CancellationToken ct)
    {
        var ids = invoices.Select(x => x.InvoiceId).ToArray();
        if (ids.Length == 0) return [];
        var allocated = await db.PaymentAllocations.AsNoTracking().Where(x => ids.Contains(x.InvoiceId))
            .GroupBy(x => x.InvoiceId).Select(group => new { Id = group.Key, Amount = group.Sum(x => x.AllocatedAmount) }).ToDictionaryAsync(x => x.Id, x => x.Amount, ct);
        var evidence = await PayOsAttempts(tenant, ids).OrderBy(x => x.CreatedAt).ThenBy(x => x.PaymentIntentId)
            .Select(x => new { x.InvoiceId, Evidence = new PayOsAttemptEvidence(x.CreatedAt, x.Status, x.ProviderStatus, x.ProviderAmountPaid, x.ProviderSyncedAt) }).ToArrayAsync(ct);
        return invoices.Select(x => new AssociationReconciliationRow(x.InvoiceId, x.InvoiceNumber, x.TenantId, x.SourceType,
            x.Status, x.TotalAmount, x.PaidAmount, allocated.GetValueOrDefault(x.InvoiceId),
            evidence.Where(p => p.InvoiceId == x.InvoiceId).Select(p => p.Evidence).ToArray())).ToArray();
    }
    public async Task<Page<AssociationReconciliationRow>> ListAsync(AssociationReconciliationFilter filter, CancellationToken ct)
    {
        using var scope = TenantData.ForTenant(filter.TenantId);
        var query = Invoices(filter.TenantId).Where(x => x.CreatedAt >= filter.From && x.CreatedAt < filter.To);
        if (filter.SourceType is { } source) query = query.Where(x => x.SourceType == source);
        var count = await query.CountAsync(ct);
        var invoices = await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.InvoiceId)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToArrayAsync(ct);
        return new(await RowsAsync(filter.TenantId, invoices, ct), filter.Page, filter.PageSize, count);
    }
    public async Task<AssociationReconciliationRow?> FindAsync(Guid tenantId, Guid invoiceId, CancellationToken ct)
    {
        using var scope = TenantData.ForTenant(tenantId);
        var invoices = await Invoices(tenantId).Where(x => x.InvoiceId == invoiceId).ToArrayAsync(ct);
        return (await RowsAsync(tenantId, invoices, ct)).SingleOrDefault();
    }
    public async Task<IReadOnlyList<Guid>> AttemptIdsAsync(Guid tenantId, Guid invoiceId, CancellationToken ct)
    {
        using var scope = TenantData.ForTenant(tenantId);
        return await PayOsAttempts(tenantId, [invoiceId]).OrderBy(x => x.CreatedAt).Select(x => x.PaymentIntentId).Take(101).ToArrayAsync(ct);
    }
}
