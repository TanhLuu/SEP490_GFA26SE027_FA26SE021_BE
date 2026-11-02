using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.Features.AssociationRevenue;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class InvoiceStore(BillingPaymentDbContext db, TimeProvider? clock = null) : IInvoiceStore, IInvoiceSourceStore
{
    public Task<T> InSourceTransactionAsync<T>(InvoiceSourceType type, Guid source, Guid tenant, Func<Task<T>> operation, CancellationToken ct) => BillingTransactions.RunAsync(db, $"billing-invoice-source:{type}:{source:D}", async () =>
    {
        // Source lock excludes tenant: a retry with changed tenant MUST conflict, never create a second obligation.
        // Shared Phase 2 tenant lock keeps price resolution consistent with concurrent rule mutations/seeding.
        await BillingTransactions.LockAsync(db, BillingTransactions.TenantKey(tenant), ct);
        return await operation();
    }, ct);
    public Task<T> InInvoiceTransactionAsync<T>(Guid id, Func<Task<T>> operation, CancellationToken ct) => BillingTransactions.RunAsync(db, $"billing-invoice:{id:D}", operation, ct);
    public async Task<IReadOnlyList<Invoice>> BySourceAsync(InvoiceSourceType type, Guid source, Guid? tenant, CancellationToken ct)
    {
        var query = db.Invoices.Where(x => x.SourceType == type && x.SourceId == source);
        if (tenant is not null)
            query = query.Where(x => x.TenantId == tenant);
        return await query.Take(2).ToArrayAsync(ct); // Detect a legacy invariant violation instead of choosing an arbitrary invoice.
    }

    public Task<Invoice?> ByIdAsync(Guid id, Guid? tenant, CancellationToken ct) => db.Invoices.SingleOrDefaultAsync(x => x.InvoiceId == id && (tenant == null || x.TenantId == tenant), ct);
    public async Task<Page<Invoice>> ListAsync(InvoiceQuery filter, Guid? tenant, CancellationToken ct)
    {
        var query = db.Invoices.AsNoTracking().AsQueryable();
        if (tenant is not null)
            query = query.Where(x => x.TenantId == tenant);
        if (filter.SourceType is not null)
            query = query.Where(x => x.SourceType == filter.SourceType);
        if (filter.SourceId is not null)
            query = query.Where(x => x.SourceId == filter.SourceId);
        if (filter.PayerType is not null)
            query = query.Where(x => x.PayerType == filter.PayerType);
        if (filter.PayerId is not null)
            query = query.Where(x => x.PayerId == filter.PayerId);
        if (filter.Status is not null)
            query = query.Where(x => x.Status == filter.Status);
        if (filter.OverdueOnly)
        {
            var now = (clock ?? TimeProvider.System).GetUtcNow();
            query = query.Where(x => x.Status == InvoiceStatus.ISSUED && x.DueAt < now && x.TotalAmount > x.PaidAmount);
        }

        if (filter.PaidFromDate is { } from && filter.PaidToDate is { } to)
        {
            var(start, end) = RevenuePeriod.Range(from, to);
            query = query.Where(x => x.PaidAt >= start && x.PaidAt < end);
        }

        var total = await query.CountAsync(ct);
        return new(await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.InvoiceId).Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToArrayAsync(ct), filter.Page, filter.PageSize, total);
    }

    public async Task<IReadOnlyList<InvoiceLine>> LinesAsync(Guid id, CancellationToken ct) => await db.InvoiceLines.AsNoTracking().Where(x => x.InvoiceId == id).OrderBy(x => x.InvoiceLineId).ToArrayAsync(ct);
    public async Task<IReadOnlyList<InvoiceStatusHistory>> HistoryAsync(Guid id, CancellationToken ct) => await db.InvoiceStatusHistories.AsNoTracking().Where(x => x.InvoiceId == id).OrderBy(x => x.ChangedAt).ThenBy(x => x.FromStatus != null).ThenBy(x => x.InvoiceStatusHistoryId).ToArrayAsync(ct);
    public async Task<IReadOnlyList<ChargeRule>> EffectiveMembershipRulesAsync(Guid tenant, Guid package, DateTimeOffset now, CancellationToken ct) => await db.ChargeRules.AsNoTracking().Where(x => x.TenantId == tenant && x.ChargeType == ChargeType.MEMBERSHIP_FEE && x.SourceRefId == package && x.Status == ActiveStatus.ACTIVE && x.EffectiveFrom <= now && (x.EffectiveTo == null || now < x.EffectiveTo)).Take(2).ToArrayAsync(ct);
    public async Task<IReadOnlyList<ChargeRule>> EffectiveEventRulesAsync(Guid tenant, Guid eventId, DateTimeOffset now, CancellationToken ct) => await db.ChargeRules.AsNoTracking().Where(x => x.TenantId == tenant && x.ChargeType == ChargeType.EVENT_FEE && x.SourceRefId == eventId && x.Status == ActiveStatus.ACTIVE && x.EffectiveFrom <= now && (x.EffectiveTo == null || now < x.EffectiveTo)).Take(2).ToArrayAsync(ct);
    public void AddInvoice(Invoice invoice, IReadOnlyList<InvoiceLine> lines, InvoiceStatusHistory initial)
    {
        db.Invoices.Add(invoice);
        db.InvoiceLines.AddRange(lines);
        db.InvoiceStatusHistories.Add(initial);
    }

    public void AddHistory(InvoiceStatusHistory history) => db.InvoiceStatusHistories.Add(history);
    public void AddEvent(OutboxMessage message) => db.OutboxMessages.Add(message);
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
}
