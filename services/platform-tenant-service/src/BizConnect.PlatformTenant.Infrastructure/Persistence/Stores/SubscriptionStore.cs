using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Common;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;

using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class SubscriptionStore(PlatformTenantDbContext db) : ISubscriptionReadStore, ISubscriptionDetailStore, ISubscriptionWriteStore, ISubscriptionSessionStore, ISubscriptionMaintenanceStore
{
    public Task<bool> ExistsAsync(Guid tenant, CancellationToken ct) => db.Tenants.AnyAsync(t => t.TenantId == tenant, ct);
    public async Task<SubscriptionPageData> PageAsync(Guid tenant, int page, int size, CancellationToken ct)
    {
        var query = ReadQuery().Where(s => s.TenantId == tenant);
        var count = await query.CountAsync(ct);
        // Newest first; the UUID keeps paging stable when two terms share a creation time.
        var rows = await query.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.SubscriptionId).Skip((page - 1) * size).Take(size).ToArrayAsync(ct);
        return new(rows, count);
    }

    public Task<TenantSubscription?> FindAsync(Guid tenant, Guid id, CancellationToken ct) => ReadQuery().SingleOrDefaultAsync(s => s.TenantId == tenant && s.SubscriptionId == id, ct);
    public Task<TenantSubscription[]> ActiveAsync(Guid tenant, CancellationToken ct) => ReadQuery().Where(s => s.TenantId == tenant && s.Status == TenantSubscriptionStatus.ACTIVE).ToArrayAsync(ct);
    public Task<Tenant?> TenantAsync(Guid tenant, CancellationToken ct) => db.Tenants.AsNoTracking().Include(t => t.Subscriptions).ThenInclude(s => s.PlanVersion).AsSplitQuery().SingleOrDefaultAsync(t => t.TenantId == tenant, ct);
    public Task<PlanVersion?> RenewalTargetAsync(Guid plan, DateTimeOffset now, CancellationToken ct) => RenewalDetailsQuery().Where(v => v.PlanId == plan && v.Plan.Status == CatalogStatus.ACTIVE && v.EffectiveFrom <= now && (v.EffectiveTo == null || v.EffectiveTo > now)).OrderByDescending(v => v.VersionNo).FirstOrDefaultAsync(ct);
    public Task<PlanVersion> VersionDetailsAsync(Guid version, CancellationToken ct) => RenewalDetailsQuery().SingleAsync(v => v.PlanVersionId == version, ct);
    public async Task<SubscriptionInstructionRow[]> InstructionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
            return[];
        return await (
            from message in db.OutboxMessages.AsNoTracking()join term in db.TenantSubscriptions.AsNoTracking()on message.AggregateId equals term.SubscriptionId
            where ids.Contains(term.SubscriptionId) && message.EventType == SubscriptionInvoiceRequest.EventType
            select new SubscriptionInstructionRow(message, term.TenantId, term.PlanVersionId, term.Operation)).ToArrayAsync(ct);
    }

    public Task<OutboxMessage?> InvoiceRequestAsync(Guid subscription, CancellationToken ct) => db.OutboxMessages.AsNoTracking().SingleOrDefaultAsync(m => m.AggregateId == subscription && m.EventType == SubscriptionInvoiceRequest.EventType, ct);
    public Task<AssociationRegistration> RegistrationAsync(Guid tenant, CancellationToken ct) => db.AssociationRegistrations.SingleAsync(r => r.ApprovedTenantId == tenant, ct);
    public Task<string> QuotaCodeAsync(Guid quota, CancellationToken ct) => db.QuotaDefinitions.Where(q => q.QuotaId == quota).Select(q => q.Code).SingleAsync(ct);
    public Task<bool> NoticeExistsAsync(Guid eventId, CancellationToken ct) => db.OutboxMessages.AnyAsync(m => m.EventId == eventId, ct);
    public async Task LockPlanAsync(Guid id, CancellationToken ct)
    {
        IQueryable<PlatformPlan> plans = db.PlatformPlans;
        if (db.Database.IsNpgsql())
            plans = db.PlatformPlans.FromSqlInterpolated($"SELECT * FROM platform_plans WHERE plan_id = {id} FOR UPDATE");
        await plans.SingleAsync(p => p.PlanId == id, ct);
    }

    public async Task<PlanVersion?> LockVersionAsync(Guid id, CancellationToken ct)
    {
        IQueryable<PlanVersion> versions = db.PlanVersions;
        if (db.Database.IsNpgsql())
            versions = db.PlanVersions.FromSqlInterpolated($"SELECT * FROM plan_versions WHERE plan_version_id = {id} FOR UPDATE");
        return await versions.Include(v => v.Plan).Include(v => v.Quotas).AsSplitQuery().SingleOrDefaultAsync(v => v.PlanVersionId == id, ct);
    }

    public Task<PlanVersion> TrackedVersionAsync(Guid id, CancellationToken ct) => db.PlanVersions.Include(v => v.Plan).Include(v => v.Quotas).SingleAsync(v => v.PlanVersionId == id, ct);
    public void Add(object entity) => db.Add(entity);
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
    public void Clear() => db.ChangeTracker.Clear();
    public async Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct, string? conflict = null, System.Data.IsolationLevel? isolation = null)
    {
        await using var tx = isolation is { } level ? await db.Database.BeginTransactionAsync(level, ct) : await db.Database.BeginTransactionAsync(ct);
        try
        {
            var result = await work();
            await tx.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateException exception)when (conflict is not null)
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw new ConflictException(conflict, exception);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Tenant?> LockTenantAsync(Guid id, CancellationToken ct)
    {
        IQueryable<Tenant> query = db.Tenants;
        if (db.Database.IsNpgsql())
            query = db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {id} FOR UPDATE");
        return await query.Include(t => t.Subscriptions).ThenInclude(s => s.PlanVersion).ThenInclude(v => v.Plan).AsSplitQuery().SingleOrDefaultAsync(t => t.TenantId == id, ct);
    }

    private IQueryable<TenantSubscription> ReadQuery() => db.TenantSubscriptions.AsNoTracking().Include(s => s.PlanVersion).ThenInclude(v => v.Plan).Include(s => s.Tenant);
    private IQueryable<PlanVersion> RenewalDetailsQuery() => db.PlanVersions.AsNoTracking().Include(v => v.Plan).Include(v => v.Features).ThenInclude(f => f.Feature).Include(v => v.Quotas).ThenInclude(q => q.Quota).AsSplitQuery();
    public async Task<Guid[]> DueTenantsAsync(DateTimeOffset now, int batchSize, CancellationToken ct)
    {
        var query = db.TenantSubscriptions.AsNoTracking().Where(s => s.Tenant.Status != TenantStatus.CLOSED && (s.Status == TenantSubscriptionStatus.ACTIVE || (s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId != null && s.Operation != SubscriptionOperation.INITIAL)));
        Guid[] ids;
        if (db.Database.IsNpgsql())
            ids = await query.Where(s => s.EndsAt <= now || (s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId != null && s.StartsAt <= now)).Select(s => s.TenantId).Distinct().OrderBy(id => id).Take(batchSize).ToArrayAsync(ct);
        else
            ids = (await query.ToArrayAsync(ct)).Where(s => s.EndsAt <= now || (s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId != null && s.StartsAt <= now)).Select(s => s.TenantId).Distinct().OrderBy(id => id).Take(batchSize).ToArray();
        return ids;
    }

    public async Task<SubscriptionCandidate[]> OverdueAsync(DateTimeOffset now, DateTimeOffset cutoff, int batchSize, CancellationToken ct)
    {
        IQueryable<TenantSubscription> candidates = db.TenantSubscriptions.AsNoTracking();
        if (db.Database.IsNpgsql())
            candidates = db.TenantSubscriptions.FromSqlInterpolated($"""
                SELECT s.* FROM tenant_subscriptions s
                JOIN outbox_messages o ON o.aggregate_id = s.subscription_id AND o.event_type = {SubscriptionInvoiceRequest.EventType}
                WHERE s.status = 'PENDING_PAYMENT' AND s.billing_invoice_id IS NULL
                  AND COALESCE((o.payload::jsonb ->> 'paymentDueAt')::timestamptz, s.created_at + interval '14 days') <= {now}
                """).AsNoTracking();
        var rows = await candidates.Where(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId == null && s.CreatedAt <= cutoff && s.Tenant.Status != TenantStatus.CLOSED).OrderBy(s => s.CreatedAt).Take(batchSize).Select(s => new SubscriptionCandidate(s.TenantId, s.SubscriptionId)).ToArrayAsync(ct);
        return rows;
    }

    public async Task<TenantSubscription[]> RenewalCandidatesAsync(DateTimeOffset now, int batchSize, CancellationToken ct)
    {
        var terms = await db.TenantSubscriptions.AsNoTracking().Where(s => s.Status == TenantSubscriptionStatus.ACTIVE && (s.Tenant.Status == TenantStatus.ACTIVE || s.Tenant.Status == TenantStatus.SUSPENDED) && s.EndsAt > now && s.EndsAt <= now.AddDays(7) && !db.TenantSubscriptions.Any(next => next.TenantId == s.TenantId && next.SubscriptionId != s.SubscriptionId && next.BillingInvoiceId != null && (next.Status == TenantSubscriptionStatus.ACTIVE || next.Status == TenantSubscriptionStatus.PENDING_PAYMENT) && next.StartsAt <= s.EndsAt && next.EndsAt > s.EndsAt) && !db.OutboxMessages.Any(m => m.AggregateId == s.SubscriptionId && m.EventType == SubscriptionRenewalNotice.EventType && m.AggregateType == (s.EndsAt <= now.AddDays(1) ? "SubscriptionRenewal1" : "SubscriptionRenewal7"))).OrderBy(s => s.EndsAt).Take(batchSize).ToArrayAsync(ct);
        return terms;
    }
}
