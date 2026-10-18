using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class SubscriptionRepository(PlatformTenantDbContext db, ISubscriptionInvoiceCancellation? cancellation = null, ILogger<SubscriptionRepository>? logger = null) : ISubscriptionRepository
{
    public async Task<PagedResponse<SubscriptionResponse>> GetPageAsync(Guid tenantId, int page, int pageSize, DateTimeOffset now, CancellationToken ct)
    {
        await EnsureTenantAsync(tenantId, ct);
        var query = ReadQuery().Where(s => s.TenantId == tenantId);
        var count = await query.CountAsync(ct);
        // UUID ordering provides stable server-side pagination on both supported test/production providers.
        var items = await query.OrderBy(s => s.SubscriptionId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
        return new(items.Select(s => Map(s, now)).ToArray(), page, pageSize, count, (int)Math.Ceiling(count / (double)pageSize));
    }

    public async Task<SubscriptionResponse> GetAsync(Guid tenantId, Guid subscriptionId, DateTimeOffset now, CancellationToken ct) =>
        Map(await ReadQuery().SingleOrDefaultAsync(s => s.TenantId == tenantId && s.SubscriptionId == subscriptionId, ct)
            ?? throw new NotFoundException("Subscription was not found in this Tenant."), now);

    public async Task<SubscriptionResponse> GetCurrentAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct)
    {
        await EnsureTenantAsync(tenantId, ct);
        var terms = await ReadQuery().Where(s => s.TenantId == tenantId && s.Status == TenantSubscriptionStatus.ACTIVE).ToArrayAsync(ct);
        return Map(CurrentSubscriptionResolver.Resolve(terms, now)
            ?? throw new NotFoundException("Tenant has no current effective subscription."), now);
    }

    public async Task<SubscriptionChangeResponse> CreateNextAsync(Guid tenantId, Guid targetPlanVersionId, SubscriptionOperation operation, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var tenant = await LockTenantAsync(tenantId, ct);
            if (tenant.Status != TenantStatus.ACTIVE) throw new ConflictException("Subscription changes require an ACTIVE Tenant.");
            var effective = CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, now);
            var current = effective ?? (operation == SubscriptionOperation.RENEW
                ? tenant.Subscriptions.Where(s => s.EndsAt <= now && s.Status != TenantSubscriptionStatus.PENDING_PAYMENT)
                    .OrderByDescending(s => s.EndsAt).FirstOrDefault() : null)
                ?? throw new ConflictException("A current or completed subscription is required for renewal.");
            if (effective is not null && current.CancelAtPeriodEnd) throw new ConflictException("The current subscription is scheduled for cancellation.");
            if (tenant.Subscriptions.Any(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT))
                throw new ConflictException("A pending subscription already exists. Cancel it before requesting another change.");
            IQueryable<PlanVersion> versions = db.PlanVersions;
            if (db.Database.IsNpgsql()) versions = db.PlanVersions.FromSqlInterpolated($"SELECT * FROM plan_versions WHERE plan_version_id = {targetPlanVersionId} FOR UPDATE");
            var target = await versions.Include(v => v.Plan).Include(v => v.Quotas).AsSplitQuery()
                .SingleOrDefaultAsync(v => v.PlanVersionId == targetPlanVersionId, ct)
                ?? throw new NotFoundException("Target PlanVersion was not found.");
            if (target.Plan.Status != CatalogStatus.ACTIVE || target.EffectiveFrom > now || target.EffectiveTo <= now)
                throw new ConflictException("Target PlanVersion is not selectable at request time.");
            if (operation == SubscriptionOperation.RENEW && target.PlanId != current.PlanVersion.PlanId)
                throw new ConflictException("Renewal must select a version of the same plan. Use change-plan for a different plan.");
            if (operation == SubscriptionOperation.CHANGE_PLAN && target.PlanVersionId == current.PlanVersionId)
                throw new ConflictException("Change-plan requires a different PlanVersion.");
            var next = TenantSubscription.CreateNext(tenantId, target.PlanVersionId, target.BillingPeriod, current.EndsAt > now ? current.EndsAt : now, now, operation);
            db.TenantSubscriptions.Add(next);
            db.OutboxMessages.Add(SubscriptionInvoiceRequest.Create(next, target, now));
            var warnings = await GetWarningsAsync(tenantId, target, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new(Map(next, now), warnings);
        }
        catch (DbUpdateException e) { await tx.RollbackAsync(CancellationToken.None); throw new ConflictException("Subscription creation conflicts with current data.", e); }
    }

    public Task<SubscriptionResponse> CancelAsync(Guid tenantId, Guid subscriptionId, string reason, DateTimeOffset now, CancellationToken ct) =>
        CancelCoreAsync(tenantId, subscriptionId, reason, now, false, ct);

    private async Task<SubscriptionResponse> CancelCoreAsync(Guid tenantId, Guid subscriptionId, string reason, DateTimeOffset now, bool overdueOnly, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var tenant = await LockTenantAsync(tenantId, ct);
            if (tenant.Status == TenantStatus.SUSPENDED) throw new ConflictException("Subscription changes are unavailable while the Tenant is suspended.");
            var term = tenant.Subscriptions.SingleOrDefault(s => s.SubscriptionId == subscriptionId)
                ?? throw new NotFoundException("Subscription was not found in this Tenant.");
            // Recheck after locking: a sweep must not cancel a term whose payment just activated it.
            if (overdueOnly && !SubscriptionPaymentDeadline.CanCancel(term, now)) return Map(term, now);
            if (term.Status == TenantSubscriptionStatus.ACTIVE && tenant.Subscriptions.Any(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT))
                throw new ConflictException("Cancel the pending next term before scheduling cancellation of the current term.");
            var unpaidCancellation = term.Status is TenantSubscriptionStatus.PENDING_PAYMENT or TenantSubscriptionStatus.CANCELLED
                && term.BillingInvoiceId is null;
            if (term.Status == TenantSubscriptionStatus.PENDING_PAYMENT && term.BillingInvoiceId is not null)
                throw new ConflictException("A paid future term cannot be cancelled as an unpaid purchase.");
            if (unpaidCancellation && term.Operation == SubscriptionOperation.INITIAL && tenant.Status != TenantStatus.PENDING)
                throw new ConflictException("Chỉ hủy gói đầu khi hiệp hội còn chờ kích hoạt và chưa thanh toán.");
            term.CancelAtEnd(now);
            if (unpaidCancellation)
            {
                var message = await db.OutboxMessages.AsNoTracking().SingleOrDefaultAsync(m => m.AggregateId == subscriptionId &&
                    m.EventType == SubscriptionInvoiceRequest.EventType, ct)
                    ?? throw new ConflictException("The original subscription invoice request is missing.");
                var source = System.Text.Json.JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(message.Payload,
                    new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
                if (source is null || source.SubscriptionId != subscriptionId || source.TenantId != tenantId ||
                    source.EventId != message.EventId || source.PlanVersionId != term.PlanVersionId || message.PayloadVersion != 1)
                    throw new ConflictException("The subscription invoice request does not match its source.");
                if (cancellation is null) throw new ServiceUnavailableException("Subscription billing cancellation is unavailable.");
                // Close provider links and void Billing before CANCELLED is committed in Platform.
                // Timeouts roll back Platform; retry safely repeats the same invoice cancellation.
                await cancellation.CancelAsync(source, reason, ct);
            }
            if (unpaidCancellation && term.Operation == SubscriptionOperation.INITIAL)
            {
                var registration = await db.AssociationRegistrations.SingleAsync(r => r.ApprovedTenantId == tenantId, ct);
                if (registration.RequestedPlanVersionId == term.PlanVersionId && !tenant.Subscriptions.Any(s => s.SubscriptionId != term.SubscriptionId && s.Operation == SubscriptionOperation.INITIAL && s.Status != TenantSubscriptionStatus.CANCELLED))
                    registration.ClearInitialPlan(term.PlanVersionId, now);
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(term, now);
        }
        catch (DomainValidationException e) { throw new ConflictException(e.Message, e); }
        catch (DbUpdateException e) { throw new ConflictException("Subscription cancellation changed concurrently.", e); }
    }

    public async Task<int> TransitionDueAsync(DateTimeOffset now, int batchSize, CancellationToken ct)
    {
        var changed = await CancelOverdueAsync(now, batchSize, ct);
        await ScheduleRenewalNoticesAsync(now, batchSize, ct);
        var query = db.TenantSubscriptions.AsNoTracking().Where(s => s.Tenant.Status != TenantStatus.CLOSED
            && (s.Status == TenantSubscriptionStatus.ACTIVE
                || (s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId != null && s.Operation != SubscriptionOperation.INITIAL)));
        Guid[] ids;
        if (db.Database.IsNpgsql())
            ids = await query.Where(s => s.EndsAt <= now || (s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId != null && s.StartsAt <= now))
                .Select(s => s.TenantId).Distinct().OrderBy(id => id).Take(batchSize).ToArrayAsync(ct);
        else
            ids = (await query.ToArrayAsync(ct)).Where(s => s.EndsAt <= now || (s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId != null && s.StartsAt <= now))
                .Select(s => s.TenantId).Distinct().OrderBy(id => id).Take(batchSize).ToArray();
        foreach (var id in ids)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var tenant = await LockTenantAsync(id, ct);
            if (tenant.Status == TenantStatus.CLOSED) { await tx.CommitAsync(ct); continue; }
            // Fail visibly if ACTIVE periods overlap; never choose an arbitrary term.
            var active = tenant.Subscriptions.Where(s => s.Status == TenantSubscriptionStatus.ACTIVE).ToArray();
            if (active.Any(a => active.Any(b => a.SubscriptionId != b.SubscriptionId && a.StartsAt < b.EndsAt && b.StartsAt < a.EndsAt)))
                throw new ConflictException("Inconsistent overlapping ACTIVE subscription periods.");
            foreach (var term in tenant.Subscriptions.Where(s => s.EndsAt <= now && (s.Status == TenantSubscriptionStatus.ACTIVE
                || (s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId != null && s.Operation != SubscriptionOperation.INITIAL))))
                if (term.FinishTerm(now)) changed++;
            var ready = tenant.Subscriptions.Where(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.Operation != SubscriptionOperation.INITIAL
                && s.BillingInvoiceId != null && s.StartsAt <= now && now < s.EndsAt).ToArray();
            if (ready.Length > 1 || (ready.Length == 1 && CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, now) != null))
                throw new ConflictException("Term activation would overlap an existing term.");
            foreach (var term in ready) if (term.ActivateScheduled(now)) changed++;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            db.ChangeTracker.Clear();
        }
        return changed;
    }

    private async Task<int> CancelOverdueAsync(DateTimeOffset now, int batchSize, CancellationToken ct)
    {
        var cutoff = now.AddDays(-SubscriptionPaymentDeadline.Days);
        var rows = await db.TenantSubscriptions.AsNoTracking().Where(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId == null
            && s.CreatedAt <= cutoff && s.Tenant.Status != TenantStatus.CLOSED && s.Tenant.Status != TenantStatus.SUSPENDED)
            .OrderBy(s => s.CreatedAt).Take(batchSize).Select(s => new { s.TenantId, s.SubscriptionId }).ToArrayAsync(ct);
        var changed = 0;
        foreach (var term in rows)
        {
            try
            {
                var result = await CancelCoreAsync(term.TenantId, term.SubscriptionId, "Tự hủy kỳ chưa thanh toán sau 14 ngày.", now, true, ct);
                if (result.Status == TenantSubscriptionStatus.CANCELLED) changed++;
            }
            catch (ConflictException) { logger?.LogWarning("Subscription {SubscriptionId} awaits payment reconciliation before expiry cancellation.", term.SubscriptionId); }
            catch (ServiceUnavailableException) { logger?.LogWarning("Subscription {SubscriptionId} cancellation will retry when Billing is available.", term.SubscriptionId); }
            finally { db.ChangeTracker.Clear(); }
        }
        return changed;
    }

    private async Task ScheduleRenewalNoticesAsync(DateTimeOffset now, int batchSize, CancellationToken ct)
    {
        var terms = await db.TenantSubscriptions.AsNoTracking().Where(s => s.Status == TenantSubscriptionStatus.ACTIVE && s.Tenant.Status == TenantStatus.ACTIVE
            && s.EndsAt > now && s.EndsAt <= now.AddDays(7)
            && !db.TenantSubscriptions.Any(next => next.TenantId == s.TenantId && next.SubscriptionId != s.SubscriptionId && next.BillingInvoiceId != null
                && (next.Status == TenantSubscriptionStatus.ACTIVE || next.Status == TenantSubscriptionStatus.PENDING_PAYMENT) && next.StartsAt <= s.EndsAt && next.EndsAt > s.EndsAt)
            && !db.OutboxMessages.Any(m => m.AggregateId == s.SubscriptionId && m.EventType == SubscriptionRenewalNotice.EventType
                && m.AggregateType == (s.EndsAt <= now.AddDays(1) ? "SubscriptionRenewal1" : "SubscriptionRenewal7")))
            .OrderBy(s => s.EndsAt).Take(batchSize).ToArrayAsync(ct);
        foreach (var candidate in terms)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var tenant = await LockTenantAsync(candidate.TenantId, ct);
            var term = tenant.Subscriptions.Single(s => s.SubscriptionId == candidate.SubscriptionId);
            if (tenant.Status == TenantStatus.ACTIVE && SubscriptionRenewalNotice.Days(term, tenant.Subscriptions, now) is { } days)
            {
                var notice = SubscriptionRenewalNotice.Create(term, days, now);
                if (!await db.OutboxMessages.AnyAsync(m => m.EventId == notice.EventId, ct)) db.OutboxMessages.Add(notice);
            }
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); db.ChangeTracker.Clear();
        }
    }

    private async Task<IReadOnlyList<QuotaChangeWarning>> GetWarningsAsync(Guid tenantId, PlanVersion target, CancellationToken ct)
    {
        var usageQuery = db.TenantUsageSnapshots.AsNoTracking().Where(s => s.TenantId == tenantId);
        if (db.Database.IsNpgsql())
            usageQuery = usageQuery.Where(s => !db.TenantUsageSnapshots.Any(newer =>
                newer.TenantId == tenantId && newer.QuotaId == s.QuotaId && newer.CapturedAt > s.CapturedAt));
        var rows = await usageQuery.ToArrayAsync(ct);
        var warnings = new List<QuotaChangeWarning>();
        foreach (var latest in rows.GroupBy(s => s.QuotaId).Select(g => g.OrderByDescending(s => s.CapturedAt).First()))
        {
            var limit = target.Quotas.SingleOrDefault(q => q.QuotaId == latest.QuotaId)?.LimitValue;
            if (limit.HasValue && latest.UsageValue > limit.Value)
                warnings.Add(new(latest.QuotaId, latest.UsageValue, limit.Value, "USAGE_EXCEEDS_TARGET_QUOTA"));
        }
        return warnings;
    }

    private IQueryable<TenantSubscription> ReadQuery() => db.TenantSubscriptions.AsNoTracking().Include(s => s.PlanVersion).Include(s => s.Tenant);
    private async Task EnsureTenantAsync(Guid id, CancellationToken ct)
    {
        if (!await db.Tenants.AnyAsync(t => t.TenantId == id, ct)) throw new NotFoundException("Tenant was not found.");
    }
    private async Task<Tenant> LockTenantAsync(Guid id, CancellationToken ct)
    {
        IQueryable<Tenant> query = db.Tenants;
        if (db.Database.IsNpgsql()) query = db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {id} FOR UPDATE");
        return await query.Include(t => t.Subscriptions).ThenInclude(s => s.PlanVersion).AsSplitQuery().SingleOrDefaultAsync(t => t.TenantId == id, ct)
            ?? throw new NotFoundException("Tenant was not found.");
    }
    private static SubscriptionResponse Map(TenantSubscription s, DateTimeOffset now) => new(s.SubscriptionId, s.TenantId,
        new(s.PlanVersion.PlanId, s.PlanVersionId, s.PlanVersion.VersionNo, s.PlanVersion.PriceAmount, s.PlanVersion.BillingPeriod),
        s.Status, s.StartsAt, s.EndsAt, s.BillingInvoiceId, s.CreatedAt, s.UpdatedAt, s.Operation,
        s.CancelAtPeriodEnd, s.CancelledAt, s.BillingInvoiceId.HasValue,
        s.Tenant.Status == TenantStatus.ACTIVE && s.IsCurrentAt(now));
}
