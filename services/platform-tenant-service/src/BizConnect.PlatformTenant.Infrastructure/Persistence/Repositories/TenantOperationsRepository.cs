using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class TenantOperationsRepository(PlatformTenantDbContext dbContext)
    : ITenantOperationsRepository
{
    public async Task<EffectiveEntitlementsResponse> GetEffectiveFeaturesAsync(Guid tenantId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants.AsNoTracking().SingleOrDefaultAsync(item => item.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var subscriptions = await dbContext.TenantSubscriptions.AsNoTracking()
            .Where(item => item.TenantId == tenantId).ToArrayAsync(cancellationToken);
        var subscription = CurrentSubscriptionResolver.Resolve(subscriptions, at);
        if (subscription is null && tenant.Status == TenantStatus.ACTIVE)
            throw new ConflictException("Tenant has no ACTIVE subscription for entitlement resolution.");
        var definitions = await dbContext.FeatureDefinitions.AsNoTracking().ToArrayAsync(cancellationToken);
        var baseline = subscription is null ? new Dictionary<Guid, bool>()
            : await dbContext.PlanVersionFeatures.AsNoTracking()
                .Where(item => item.PlanVersionId == subscription.PlanVersionId)
                .ToDictionaryAsync(item => item.FeatureId, _ => true, cancellationToken);
        var preferences = await dbContext.TenantSettings.AsNoTracking()
            .Where(item => item.TenantId == tenantId)
            .ToDictionaryAsync(item => item.SettingKey, cancellationToken);
        var features = definitions.OrderBy(item => item.Code).Select(definition =>
        {
            preferences.TryGetValue(TenantFeaturePreferences.Key(definition.Code), out var preference);
            if (BizConnect.PlatformTenant.Application.PlatformCatalog.ImplementedCatalog.Definition.Features.Any(f => f.Code == definition.Code && f.IsCore))
                return new EffectiveFeatureResponse(definition.FeatureId, definition.Code, definition.Name, subscription is not null,
                    "BASIC", true, subscription is not null && tenant.Status == TenantStatus.ACTIVE);
            return TenantFeaturePreferences.Resolve(definition, baseline.GetValueOrDefault(definition.FeatureId),
                preference, tenant.Status);
        }).ToArray();
        return new EffectiveEntitlementsResponse(tenantId, tenant.Status == TenantStatus.ACTIVE, at.ToUniversalTime(), features);
    }

    public async Task<EffectiveFeatureResponse> SetFeaturePreferenceAsync(Guid tenantId, string featureCode,
        bool enabled, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (BizConnect.PlatformTenant.Application.PlatformCatalog.ImplementedCatalog.Definition.Features.Any(f => f.Code == featureCode && f.IsCore))
            throw new ApplicationValidationException("Basic membership access cannot be disabled.");
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Serialize preference writes with lifecycle/subscription changes on this tenant.
            var tenant = await LoadTenantWithLockAsync(tenantId, cancellationToken)
                ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
            var definition = await dbContext.FeatureDefinitions.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Code == featureCode, cancellationToken);
            if (definition is null || !string.Equals(definition.Code, featureCode, StringComparison.Ordinal))
                throw new NotFoundException("The canonical feature code was not found.");
            var effective = (await GetEffectiveFeaturesAsync(tenantId, at, cancellationToken)).Features
                .Single(item => item.FeatureId == definition.FeatureId);
            TenantFeaturePreferences.EnsureCanWrite(tenant.Status, effective.PlatformEnabled, enabled);
            var key = TenantFeaturePreferences.Key(definition.Code);
            var preference = await dbContext.TenantSettings.SingleOrDefaultAsync(
                item => item.TenantId == tenantId && item.SettingKey == key, cancellationToken);
            if (preference is null)
            {
                preference = TenantSetting.Create(tenantId, key, enabled, at);
                dbContext.TenantSettings.Add(preference);
            }
            else
            {
                preference.Update(enabled, at);
            }
            await SaveConflictAsync("Feature preference changed concurrently.", cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return effective with { TenantEnabled = enabled, OperationalEnabled = effective.PlatformEnabled && enabled };
        }
        catch { await transaction.RollbackAsync(CancellationToken.None); throw; }
    }

    public async Task<EffectiveQuotasResponse> GetEffectiveQuotasAsync(Guid tenantId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants.AsNoTracking().SingleOrDefaultAsync(item => item.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var subscription = await LoadActiveSubscriptionAsync(tenantId, at, cancellationToken);
        var baselineRows = await dbContext.PlanVersionQuotas.AsNoTracking().Include(item => item.Quota)
            .Where(item => item.PlanVersionId == subscription.PlanVersionId).ToArrayAsync(cancellationToken);
        var quotas = baselineRows.Select(planQuota => new EffectiveQuotaResponse(
            planQuota.QuotaId, planQuota.Quota.Code, planQuota.Quota.Name, planQuota.Quota.Unit,
            planQuota.LimitValue, "PLAN")).OrderBy(item => item.Code).ToArray();
        return new EffectiveQuotasResponse(tenantId, tenant.Status == TenantStatus.ACTIVE, at.ToUniversalTime(), quotas);
    }

    public async Task<TenantUsageResponse> RecordUsageAsync(RecordTenantUsageSnapshot snapshot, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var tenant = await LoadTenantWithLockAsync(snapshot.TenantId, cancellationToken)
            ?? throw new NotFoundException($"Tenant '{snapshot.TenantId}' was not found.");
        if (tenant.Status == TenantStatus.CLOSED) throw new ConflictException("Cannot record usage for a CLOSED Tenant.");
        var quota = await dbContext.QuotaDefinitions.SingleOrDefaultAsync(item => item.QuotaId == snapshot.QuotaId, cancellationToken)
            ?? throw new NotFoundException($"QuotaDefinition '{snapshot.QuotaId}' was not found.");
        var entity = TenantUsageSnapshot.Create(snapshot.TenantId, snapshot.QuotaId, snapshot.UsageValue, snapshot.PeriodStart, snapshot.PeriodEnd, snapshot.CapturedAt);
        dbContext.TenantUsageSnapshots.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        var limit = await ResolveQuotaLimitAsync(snapshot.TenantId, snapshot.QuotaId, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MapUsage(entity, quota, limit);
    }

    public async Task<IReadOnlyList<TenantUsageResponse>> GetUsageAsync(Guid tenantId, Guid? quotaId, DateTimeOffset? periodStart, DateTimeOffset? periodEnd, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await EnsureTenantExistsAsync(tenantId, cancellationToken);
        var query = dbContext.TenantUsageSnapshots.AsNoTracking().Include(item => item.Quota)
            .Where(item => item.TenantId == tenantId);
        if (quotaId.HasValue) query = query.Where(item => item.QuotaId == quotaId.Value);
        if (dbContext.Database.IsNpgsql())
        {
            if (periodStart.HasValue) query = query.Where(item => item.PeriodEnd > periodStart.Value);
            if (periodEnd.HasValue) query = query.Where(item => item.PeriodStart < periodEnd.Value);
        }
        var rows = await query.ToArrayAsync(cancellationToken);
        var filtered = rows.Where(item => (!quotaId.HasValue || item.QuotaId == quotaId.Value)
            && (!periodStart.HasValue || item.PeriodEnd > periodStart.Value)
            && (!periodEnd.HasValue || item.PeriodStart < periodEnd.Value)).OrderByDescending(item => item.PeriodEnd).ToArray();
        var active = await dbContext.TenantSubscriptions.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.Status == TenantSubscriptionStatus.ACTIVE).ToArrayAsync(cancellationToken);
        var current = CurrentSubscriptionResolver.Resolve(active, now);
        var limits = current is null ? new Dictionary<Guid, decimal>()
            : (await GetEffectiveQuotasAsync(tenantId, now, cancellationToken)).Quotas.ToDictionary(item => item.QuotaId, item => item.LimitValue);
        return filtered.Select(item => MapUsage(item, item.Quota, limits.TryGetValue(item.QuotaId, out var limit) ? limit : null)).ToArray();
    }

    public async Task<TenantLifecycleResponse> ChangeSuspensionAsync(Guid tenantId, Guid actorId, bool suspend,
        TenantSuspensionRequest request, DateTimeOffset now, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var tenant = await LoadTenantWithLockAsync(tenantId, ct) ?? throw new NotFoundException("Tenant was not found.");
        if (request.Version is null || request.Version != tenant.Version) throw new ConflictException("Tenant was updated. Reload before trying again.");
        try
        {
            if (suspend) tenant.Suspend(actorId, request.Reason, now); else tenant.Restore(actorId, request.Reason, now);
        }
        catch (DomainValidationException error) { throw new ConflictException(error.Message, error); }
        // A temporary suspension preserves IAM grants; only the separate closing flow may revoke them.
        var history = tenant.StatusHistory.Last();
        dbContext.OutboxMessages.Add(OutboxMessage.Create(Guid.NewGuid(), "platform.tenant.status_changed.v1", "Tenant", tenantId, 1,
            System.Text.Json.JsonSerializer.Serialize(new { tenantId, status = tenant.Status.ToString(), reason = history.Reason }), now));
        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return MapLifecycle(tenant, false);
    }

    public Task<TenantLifecycleResponse> ReactivateAsync(Guid tenantId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken) =>
        ChangeLifecycleAsync(tenantId, tenant => tenant.Reactivate(actorId, now), now, cancellationToken);

    public Task<TenantLifecycleResponse> StartClosingAsync(Guid tenantId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken) =>
        ChangeLifecycleAsync(tenantId, tenant => tenant.StartClosing(actorId, now), now, cancellationToken);

    public Task<TenantLifecycleResponse> CloseAsync(Guid tenantId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken) =>
        ChangeLifecycleAsync(tenantId, tenant => tenant.Close(actorId, now), now, cancellationToken);

    private async Task<TenantLifecycleResponse> ChangeLifecycleAsync(Guid tenantId, Func<Tenant, bool> transition, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var tenant = await LoadTenantWithLockAsync(tenantId, cancellationToken)
                ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
            var changed = transition(tenant);
            if (changed)
            {
                var owner = await dbContext.AssociationRegistrations.Where(r => r.ApprovedTenantId == tenantId)
                    .Select(r => (Guid?)r.SubmittedByAccountId).SingleOrDefaultAsync(cancellationToken);
                if (owner.HasValue && owner.Value != Guid.Empty)
                {
                    dbContext.OutboxMessages.Add(BizConnect.PlatformTenant.Application.Integration.AssociationAdminAccessRequest.Create(
                        tenant.Status == TenantStatus.ACTIVE
                            ? BizConnect.PlatformTenant.Application.Integration.IntegrationEventTypes.AssociationAdminAccessActivationRequested
                            : BizConnect.PlatformTenant.Application.Integration.IntegrationEventTypes.AssociationAdminAccessRevocationRequested,
                        owner.Value, tenantId, now, tenant.Version));
                }
            }
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return MapLifecycle(tenant, !changed);
        }
        catch (DomainValidationException exception) { await transaction.RollbackAsync(CancellationToken.None); throw new ConflictException(exception.Message, exception); }
        catch { await transaction.RollbackAsync(CancellationToken.None); throw; }
    }

    private async Task<Tenant?> LoadTenantWithLockAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        IQueryable<Tenant> query = dbContext.Tenants;
        if (dbContext.Database.IsNpgsql()) query = dbContext.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {tenantId} FOR UPDATE");
        return await query.Include(item => item.Subscriptions).Include(item => item.StatusHistory).AsSplitQuery()
            .SingleOrDefaultAsync(item => item.TenantId == tenantId, cancellationToken);
    }

    private async Task<TenantSubscription> LoadActiveSubscriptionAsync(Guid tenantId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var subscriptions = await dbContext.TenantSubscriptions.AsNoTracking().Where(item => item.TenantId == tenantId).ToArrayAsync(cancellationToken);
        return CurrentSubscriptionResolver.Resolve(subscriptions, at)
            ?? throw new ConflictException("Tenant has no ACTIVE subscription for entitlement resolution.");
    }

    private async Task<decimal?> ResolveQuotaLimitAsync(Guid tenantId, Guid quotaId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        try { return (await GetEffectiveQuotasAsync(tenantId, at, cancellationToken)).Quotas.SingleOrDefault(item => item.QuotaId == quotaId)?.LimitValue; }
        catch (ConflictException) { return null; }
    }

    private async Task EnsureTenantExistsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (!await dbContext.Tenants.AsNoTracking().AnyAsync(item => item.TenantId == tenantId, cancellationToken))
            throw new NotFoundException($"Tenant '{tenantId}' was not found.");
    }

    private async Task SaveConflictAsync(string message, CancellationToken cancellationToken)
    {
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException exception) { throw new ConflictException(message, exception); }
    }

    private static TenantUsageResponse MapUsage(TenantUsageSnapshot item, QuotaDefinition quota, decimal? limit) =>
        new(item.UsageSnapshotId, new QuotaSummaryResponse(quota.QuotaId, quota.Code, quota.Name, quota.Unit), item.UsageValue, limit,
            limit.HasValue && limit.Value != 0 ? item.UsageValue / limit.Value * 100m : null, item.PeriodStart, item.PeriodEnd, item.CapturedAt);
    private static TenantLifecycleResponse MapLifecycle(Tenant tenant, bool already) =>
        new(tenant.TenantId, tenant.Status, tenant.ActivatedAt, tenant.ClosedAt, tenant.UpdatedAt, tenant.Version, already);
}
