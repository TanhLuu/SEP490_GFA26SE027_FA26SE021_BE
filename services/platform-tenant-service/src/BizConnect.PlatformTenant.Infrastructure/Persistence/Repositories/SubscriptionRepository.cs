using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class SubscriptionRepository(PlatformTenantDbContext db, ISubscriptionInvoiceCancellation? cancellation = null, ILogger<SubscriptionRepository>? logger = null, ITenantLiveUsageReader? liveUsage = null) : ISubscriptionRepository
{
    public async Task<PagedResponse<SubscriptionResponse>> GetPageAsync(Guid tenantId, int page, int pageSize, DateTimeOffset now, CancellationToken ct)
    {
        await EnsureTenantAsync(tenantId, ct);
        var query = ReadQuery().Where(s => s.TenantId == tenantId);
        var count = await query.CountAsync(ct);
        // UUID ordering provides stable server-side pagination on both supported test/production providers.
        var items = await query.OrderBy(s => s.SubscriptionId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
        var immediate = await SubscriptionImmediateChange.InstructionsAsync(db, items.Where(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT)
            .Select(s => s.SubscriptionId).ToArray(), ct);
        return new(items.Select(s => Map(s, now, immediate.Contains(s.SubscriptionId))).ToArray(), page, pageSize, count, (int)Math.Ceiling(count / (double)pageSize));
    }

    public async Task<SubscriptionResponse> GetAsync(Guid tenantId, Guid subscriptionId, DateTimeOffset now, CancellationToken ct)
    {
        var term = await ReadQuery().SingleOrDefaultAsync(s => s.TenantId == tenantId && s.SubscriptionId == subscriptionId, ct)
            ?? throw new NotFoundException("Subscription was not found in this Tenant.");
        var immediate = term.Status == TenantSubscriptionStatus.PENDING_PAYMENT
            && (await SubscriptionImmediateChange.InstructionsAsync(db, [subscriptionId], ct)).Contains(subscriptionId);
        return Map(term, now, immediate);
    }

    public async Task<SubscriptionResponse> GetCurrentAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct)
    {
        await EnsureTenantAsync(tenantId, ct);
        var terms = await ReadQuery().Where(s => s.TenantId == tenantId && s.Status == TenantSubscriptionStatus.ACTIVE).ToArrayAsync(ct);
        return Map(CurrentSubscriptionResolver.Resolve(terms, now)
            ?? throw new NotFoundException("Tenant has no current effective subscription."), now);
    }

    public async Task<SubscriptionRenewalPreviewResponse> GetRenewalPreviewAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var tenant = await db.Tenants.AsNoTracking().Include(t => t.Subscriptions).ThenInclude(s => s.PlanVersion)
            .AsSplitQuery().SingleOrDefaultAsync(t => t.TenantId == tenantId, ct)
            ?? throw new NotFoundException("Không tìm thấy hiệp hội.");
        EnsureCanPurchase(tenant);
        var current = RenewalReference(tenant, now);
        var target = await RenewalTargetAsync(current.PlanVersion.PlanId, now, ct);
        var original = await RenewalDetailsQuery().SingleAsync(v => v.PlanVersionId == current.PlanVersionId, ct);
        var startsAt = current.EndsAt > now ? current.EndsAt : now;
        var previous = MapRenewalVersion(original);
        var renewal = MapRenewalVersion(target);
        var benefitsChanged = !previous.Features.Select(f => f.Code).SequenceEqual(renewal.Features.Select(f => f.Code))
            || !previous.Quotas.Select(q => (q.Code, q.LimitValue)).SequenceEqual(renewal.Quotas.Select(q => (q.Code, q.LimitValue)))
            || !(original.AiModels ?? []).OrderBy(m => m.ProviderCode).ThenBy(m => m.ModelCode)
                .SequenceEqual((target.AiModels ?? []).OrderBy(m => m.ProviderCode).ThenBy(m => m.ModelCode));
        var result = new SubscriptionRenewalPreviewResponse(current.SubscriptionId, target.Plan.Name, previous, renewal,
            startsAt, TenantSubscription.CalculateEndsAt(startsAt, target.BillingPeriod), original.PriceAmount != target.PriceAmount, benefitsChanged);
        await tx.CommitAsync(ct);
        return result;
    }

    public Task<SubscriptionChangeResponse> RenewAsync(Guid tenantId, RenewSubscriptionRequest request, DateTimeOffset now, CancellationToken ct) =>
        CreateNextCoreAsync(tenantId, request.ExpectedPlanVersionId, SubscriptionOperation.RENEW, now, ct,
            activateImmediately: false, expectedSubscriptionId: request.ExpectedSubscriptionId);

    public Task<SubscriptionChangeResponse> CreateNextAsync(Guid tenantId, Guid targetPlanVersionId, SubscriptionOperation operation, DateTimeOffset now, CancellationToken ct, bool activateImmediately = false) =>
        CreateNextCoreAsync(tenantId, targetPlanVersionId, operation, now, ct, activateImmediately);

    private async Task<SubscriptionChangeResponse> CreateNextCoreAsync(Guid tenantId, Guid targetPlanVersionId, SubscriptionOperation operation,
        DateTimeOffset now, CancellationToken ct, bool activateImmediately, Guid? expectedSubscriptionId = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var tenant = await LockTenantAsync(tenantId, ct);
            EnsureCanPurchase(tenant);
            var effective = CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, now);
            var current = effective ?? (operation == SubscriptionOperation.RENEW
                ? RenewalReference(tenant, now) : null)
                ?? throw new ConflictException("A current or completed subscription is required for renewal.");
            PlanVersion target;
            if (operation == SubscriptionOperation.RENEW)
            {
                // Catalog publication/metadata changes use this same plan row lock. Re-evaluate after acquiring it.
                IQueryable<PlatformPlan> plans = db.PlatformPlans;
                if (db.Database.IsNpgsql()) plans = db.PlatformPlans.FromSqlInterpolated($"SELECT * FROM platform_plans WHERE plan_id = {current.PlanVersion.PlanId} FOR UPDATE");
                await plans.SingleAsync(p => p.PlanId == current.PlanVersion.PlanId, ct);
                target = await RenewalTargetAsync(current.PlanVersion.PlanId, now, ct);
                if (expectedSubscriptionId.HasValue && current.SubscriptionId != expectedSubscriptionId.Value
                    || target.PlanVersionId != targetPlanVersionId)
                    throw new ConflictException("Thông tin gói hoặc kỳ đăng ký đã thay đổi. Vui lòng xem lại thông tin gia hạn trước khi xác nhận.");
                target = await db.PlanVersions.Include(v => v.Plan).Include(v => v.Quotas)
                    .SingleAsync(v => v.PlanVersionId == target.PlanVersionId, ct);
            }
            else
            {
                IQueryable<PlanVersion> versions = db.PlanVersions;
                if (db.Database.IsNpgsql()) versions = db.PlanVersions.FromSqlInterpolated($"SELECT * FROM plan_versions WHERE plan_version_id = {targetPlanVersionId} FOR UPDATE");
                target = await versions.Include(v => v.Plan).Include(v => v.Quotas).AsSplitQuery()
                    .SingleOrDefaultAsync(v => v.PlanVersionId == targetPlanVersionId, ct)
                    ?? throw new NotFoundException("Target PlanVersion was not found.");
            }
            if (target.Plan.Status != CatalogStatus.ACTIVE || target.EffectiveFrom > now || target.EffectiveTo <= now)
                throw new ConflictException("Target PlanVersion is not selectable at request time.");
            if (operation == SubscriptionOperation.CHANGE_PLAN && target.PlanVersionId == current.PlanVersionId)
                throw new ConflictException("Change-plan requires a different PlanVersion.");
            if (activateImmediately && operation != SubscriptionOperation.CHANGE_PLAN)
                throw new ConflictException("Chỉ đổi gói mới được kích hoạt ngay sau thanh toán.");
            var next = TenantSubscription.CreateNext(tenantId, target.PlanVersionId, target.BillingPeriod,
                activateImmediately ? now : current.EndsAt > now ? current.EndsAt : now, now, operation);
            db.TenantSubscriptions.Add(next);
            db.OutboxMessages.Add(SubscriptionInvoiceRequest.Create(next, target, now, activateImmediately));
            var warnings = await GetWarningsAsync(tenantId, target, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new(Map(next, now, activateImmediately), warnings);
        }
        catch (DbUpdateException e) { await tx.RollbackAsync(CancellationToken.None); throw new ConflictException("Subscription creation conflicts with current data.", e); }
    }

    public Task<SubscriptionResponse> CancelAsync(Guid tenantId, Guid subscriptionId, string reason, DateTimeOffset now, CancellationToken ct) =>
        CancelCoreAsync(tenantId, subscriptionId, reason, now, false, ct);

    public async Task<SubscriptionResponse> ActivateNowAsync(Guid tenantId, Guid subscriptionId, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var tenant = await LockTenantAsync(tenantId, ct);
            var next = tenant.Subscriptions.SingleOrDefault(s => s.SubscriptionId == subscriptionId)
                ?? throw new NotFoundException("Không tìm thấy kỳ đăng ký của hiệp hội.");
            SubscriptionImmediateChange.Apply(tenant, next, now, allowPaidRenewal: true);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(next, now);
        }
        catch (DbUpdateException e) { throw new ConflictException("Kỳ đăng ký đã thay đổi đồng thời. Vui lòng tải lại.", e); }
    }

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
            if (overdueOnly)
            {
                var originalRequest = await db.OutboxMessages.AsNoTracking().SingleOrDefaultAsync(m => m.AggregateId == subscriptionId && m.EventType == SubscriptionInvoiceRequest.EventType, ct)
                    ?? throw new ConflictException("The original subscription invoice request is missing.");
                var originalSource = System.Text.Json.JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(originalRequest.Payload,
                    new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))
                    ?? throw new ConflictException("The original subscription invoice request is invalid.");
                if (!SubscriptionPaymentDeadline.CanCancel(term, now, SubscriptionPaymentDeadline.DueAt(originalSource))) return Map(term, now);
            }
            if (term.Status is not (TenantSubscriptionStatus.PENDING_PAYMENT or TenantSubscriptionStatus.CANCELLED) || term.BillingInvoiceId is not null)
                throw new ConflictException("Chỉ hủy yêu cầu mua gói chưa xác nhận thanh toán. Gói đã thanh toán tiếp tục theo thời hạn đã mua.");
            if (term.Operation == SubscriptionOperation.INITIAL && tenant.Status != TenantStatus.PENDING)
                throw new ConflictException("Chỉ hủy gói đầu khi hiệp hội còn chờ kích hoạt và chưa thanh toán.");
            term.CancelUnpaidPurchase(now);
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
            if (term.Operation == SubscriptionOperation.INITIAL)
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
            var pending = tenant.Subscriptions.Where(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId != null).ToArray();
            var immediate = await SubscriptionImmediateChange.InstructionsAsync(db, pending.Select(s => s.SubscriptionId).ToArray(), ct);
            if (tenant.Status == TenantStatus.ACTIVE)
                foreach (var term in pending.Where(s => immediate.Contains(s.SubscriptionId)))
                    if (SubscriptionImmediateChange.Apply(tenant, term, now)) changed++;
            foreach (var term in tenant.Subscriptions.Where(s => s.EndsAt <= now && (s.Status == TenantSubscriptionStatus.ACTIVE
                || (s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && !immediate.Contains(s.SubscriptionId) && s.BillingInvoiceId != null && s.Operation != SubscriptionOperation.INITIAL))))
                if (term.FinishTerm(now)) changed++;
            var ready = tenant.Subscriptions.Where(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && !immediate.Contains(s.SubscriptionId) && s.Operation != SubscriptionOperation.INITIAL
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
        IQueryable<TenantSubscription> candidates = db.TenantSubscriptions.AsNoTracking();
        if (db.Database.IsNpgsql())
            candidates = db.TenantSubscriptions.FromSqlInterpolated($"""
                SELECT s.* FROM tenant_subscriptions s
                JOIN outbox_messages o ON o.aggregate_id = s.subscription_id AND o.event_type = {SubscriptionInvoiceRequest.EventType}
                WHERE s.status = 'PENDING_PAYMENT' AND s.billing_invoice_id IS NULL
                  AND COALESCE((o.payload::jsonb ->> 'paymentDueAt')::timestamptz, s.created_at + interval '14 days') <= {now}
                """).AsNoTracking();
        var rows = await candidates.Where(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId == null
            && s.CreatedAt <= cutoff && s.Tenant.Status != TenantStatus.CLOSED && s.Tenant.Status != TenantStatus.SUSPENDED)
            .OrderBy(s => s.CreatedAt).Take(batchSize).Select(s => new { s.TenantId, s.SubscriptionId }).ToArrayAsync(ct);
        var changed = 0;
        foreach (var term in rows)
        {
            try
            {
                var result = await CancelCoreAsync(term.TenantId, term.SubscriptionId, "Tự hủy yêu cầu quá hạn thanh toán.", now, true, ct);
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
        if (liveUsage is null) throw new InvalidOperationException("Live usage reader must be configured.");
        var company = await liveUsage.ReadAsync(tenantId, ct);
        var warnings = new List<QuotaChangeWarning>();
        foreach (var quota in target.Quotas)
        {
            var code = await db.QuotaDefinitions.Where(q => q.QuotaId == quota.QuotaId).Select(q => q.Code).SingleAsync(ct);
            decimal? used = code == "ACTIVE_MEMBERS" ? company.ActiveMembers + company.ReservedMembers : null;
            if (code == "AI_ANALYSES_PER_MONTH") used = (await liveUsage.AnalysesAsync(tenantId, ct)).AnalysesUsed;
            if (used > quota.LimitValue) warnings.Add(new(quota.QuotaId, used.Value, quota.LimitValue, "USAGE_EXCEEDS_TARGET_QUOTA"));
        }
        return warnings;
    }

    private static void EnsureCanPurchase(Tenant tenant)
    {
        if (tenant.Status != TenantStatus.ACTIVE) throw new ConflictException("Hiệp hội phải đang hoạt động để mua hoặc gia hạn gói.");
        if (tenant.Subscriptions.Any(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT))
            throw new ConflictException("Đã có kỳ đăng ký chờ xử lý. Thanh toán hoặc hủy yêu cầu chưa trả tiền trước khi mua tiếp.");
    }

    private static TenantSubscription RenewalReference(Tenant tenant, DateTimeOffset now) =>
        CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, now)
        ?? tenant.Subscriptions.Where(s => (s.CancelledAt ?? s.EndsAt) <= now && s.BillingInvoiceId != null && s.Status != TenantSubscriptionStatus.PENDING_PAYMENT)
            .OrderByDescending(s => s.CancelledAt ?? s.EndsAt).ThenByDescending(s => s.StartsAt).FirstOrDefault()
        ?? throw new ConflictException("Không có gói đã thanh toán để gia hạn.");

    private IQueryable<PlanVersion> RenewalDetailsQuery() => db.PlanVersions.AsNoTracking().Include(v => v.Plan)
        .Include(v => v.Features).ThenInclude(f => f.Feature).Include(v => v.Quotas).ThenInclude(q => q.Quota).AsSplitQuery();

    private async Task<PlanVersion> RenewalTargetAsync(Guid planId, DateTimeOffset now, CancellationToken ct) =>
        await RenewalDetailsQuery().Where(v => v.PlanId == planId && v.Plan.Status == CatalogStatus.ACTIVE
            && v.EffectiveFrom <= now && (v.EffectiveTo == null || v.EffectiveTo > now))
            .OrderByDescending(v => v.VersionNo).FirstOrDefaultAsync(ct)
        ?? throw new ApplicationValidationException("Gói hiện tại đã ngừng bán hoặc chưa có cấu hình được phép gia hạn. Vui lòng chọn Đổi gói.", "SUBSCRIPTION_RENEWAL_UNAVAILABLE");

    private static PlanVersionResponse MapRenewalVersion(PlanVersion version) => new(version.PlanVersionId, version.PlanId,
        version.VersionNo, version.PriceAmount, version.BillingPeriod, version.EffectiveFrom, version.EffectiveTo, version.CreatedAt,
        version.Features.OrderBy(f => f.Feature.Code).Select(f => new PlanVersionFeatureResponse(f.FeatureId, f.Feature.Code, f.Feature.Name, f.Feature.Status)).ToArray(),
        version.Quotas.OrderBy(q => q.Quota.Code).Select(q => new PlanVersionQuotaResponse(q.QuotaId, q.Quota.Code, q.Quota.Name, q.Quota.Unit, q.LimitValue)).ToArray(), version.AiModels);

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
    private static SubscriptionResponse Map(TenantSubscription s, DateTimeOffset now, bool activatesImmediately = false) => new(s.SubscriptionId, s.TenantId,
        new(s.PlanVersion.PlanId, s.PlanVersionId, s.PlanVersion.VersionNo, s.PlanVersion.PriceAmount, s.PlanVersion.BillingPeriod),
        s.Status, s.StartsAt, s.EndsAt, s.BillingInvoiceId, s.CreatedAt, s.UpdatedAt, s.Operation,
        s.CancelledAt, s.BillingInvoiceId.HasValue,
        s.Tenant.Status == TenantStatus.ACTIVE && s.IsCurrentAt(now), activatesImmediately);
}
