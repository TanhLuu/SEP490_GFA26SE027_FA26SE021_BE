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
    public async Task<TenantFeatureOverrideResponse> CreateFeatureOverrideAsync(Guid tenantId, CreateFeatureOverrideRequest request, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var tenant = await LoadTenantWithLockAsync(tenantId, cancellationToken)
                ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
            ValidateOverrideTenant(tenant, request.EffectiveFrom, now);
            var feature = await dbContext.FeatureDefinitions.SingleOrDefaultAsync(item => item.FeatureId == request.FeatureId, cancellationToken)
                ?? throw new NotFoundException($"FeatureDefinition '{request.FeatureId}' was not found.");
            if (BizConnect.PlatformTenant.Application.PlatformCatalog.ImplementedCatalog.Definition.Features.Any(f => f.Code == feature.Code && f.IsCore))
                throw new ApplicationValidationException("Basic membership access cannot be overridden. Configure its quota instead.");
            var existing = await dbContext.TenantFeatureOverrides
                .Where(item => item.TenantId == tenantId && item.FeatureId == request.FeatureId)
                .ToArrayAsync(cancellationToken);
            if (existing.Any(item => item.Overlaps(request.EffectiveFrom, request.EffectiveTo)))
            {
                throw new ConflictException("The feature override effective period overlaps an existing override.");
            }

            var entity = TenantFeatureOverride.Create(tenantId, request.FeatureId, request.IsEnabled, request.Reason, request.EffectiveFrom, request.EffectiveTo, actorId, now);
            dbContext.TenantFeatureOverrides.Add(entity);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return MapFeatureOverride(entity, feature);
        }
        catch { await transaction.RollbackAsync(CancellationToken.None); throw; }
    }

    public async Task<IReadOnlyList<TenantFeatureOverrideResponse>> GetFeatureOverridesAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await EnsureTenantExistsAsync(tenantId, cancellationToken);
        var items = await dbContext.TenantFeatureOverrides.AsNoTracking().Include(item => item.Feature)
            .Where(item => item.TenantId == tenantId).ToArrayAsync(cancellationToken);
        return items.OrderByDescending(item => item.EffectiveFrom).Select(item => MapFeatureOverride(item, item.Feature)).ToArray();
    }

    public async Task<TenantFeatureOverrideResponse> ExpireFeatureOverrideAsync(Guid tenantId, Guid overrideId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var entity = await dbContext.TenantFeatureOverrides.Include(item => item.Feature)
            .SingleOrDefaultAsync(item => item.OverrideId == overrideId && item.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException($"TenantFeatureOverride '{overrideId}' was not found.");
        try { entity.Expire(now); }
        catch (DomainValidationException exception) { throw new ConflictException(exception.Message, exception); }
        await SaveConflictAsync("Feature override changed concurrently.", cancellationToken);
        return MapFeatureOverride(entity, entity.Feature);
    }

    public async Task<TenantQuotaOverrideResponse> CreateQuotaOverrideAsync(Guid tenantId, CreateQuotaOverrideRequest request, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var tenant = await LoadTenantWithLockAsync(tenantId, cancellationToken)
                ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
            ValidateOverrideTenant(tenant, request.EffectiveFrom, now);
            var quota = await dbContext.QuotaDefinitions.SingleOrDefaultAsync(item => item.QuotaId == request.QuotaId, cancellationToken)
                ?? throw new NotFoundException($"QuotaDefinition '{request.QuotaId}' was not found.");
            if (BizConnect.PlatformTenant.Application.PlatformCatalog.ImplementedCatalog.Definition.Quotas.Any(q => q.Code == quota.Code)
                && request.LimitValue != decimal.Truncate(request.LimitValue))
                throw new ApplicationValidationException("Membership/event quota overrides require whole numbers.");
            var existing = await dbContext.TenantQuotaOverrides
                .Where(item => item.TenantId == tenantId && item.QuotaId == request.QuotaId)
                .ToArrayAsync(cancellationToken);
            if (existing.Any(item => item.Overlaps(request.EffectiveFrom, request.EffectiveTo)))
            {
                throw new ConflictException("The quota override effective period overlaps an existing override.");
            }

            var entity = TenantQuotaOverride.Create(tenantId, request.QuotaId, request.LimitValue, request.Reason, request.EffectiveFrom, request.EffectiveTo, actorId, now);
            dbContext.TenantQuotaOverrides.Add(entity);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return MapQuotaOverride(entity, quota);
        }
        catch { await transaction.RollbackAsync(CancellationToken.None); throw; }
    }

    public async Task<IReadOnlyList<TenantQuotaOverrideResponse>> GetQuotaOverridesAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await EnsureTenantExistsAsync(tenantId, cancellationToken);
        var items = await dbContext.TenantQuotaOverrides.AsNoTracking().Include(item => item.Quota)
            .Where(item => item.TenantId == tenantId).ToArrayAsync(cancellationToken);
        return items.OrderByDescending(item => item.EffectiveFrom).Select(item => MapQuotaOverride(item, item.Quota)).ToArray();
    }

    public async Task<TenantQuotaOverrideResponse> ExpireQuotaOverrideAsync(Guid tenantId, Guid overrideId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var entity = await dbContext.TenantQuotaOverrides.Include(item => item.Quota)
            .SingleOrDefaultAsync(item => item.OverrideId == overrideId && item.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException($"TenantQuotaOverride '{overrideId}' was not found.");
        try { entity.Expire(now); }
        catch (DomainValidationException exception) { throw new ConflictException(exception.Message, exception); }
        await SaveConflictAsync("Quota override changed concurrently.", cancellationToken);
        return MapQuotaOverride(entity, entity.Quota);
    }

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
        var overrides = (await dbContext.TenantFeatureOverrides.AsNoTracking()
            .Where(item => item.TenantId == tenantId).ToArrayAsync(cancellationToken))
            .Where(item => item.IsEffectiveAt(at)).ToDictionary(item => item.FeatureId);
        var preferences = await dbContext.TenantSettings.AsNoTracking()
            .Where(item => item.TenantId == tenantId)
            .ToDictionaryAsync(item => item.SettingKey, cancellationToken);
        var features = definitions.OrderBy(item => item.Code).Select(definition =>
        {
            overrides.TryGetValue(definition.FeatureId, out var activeOverride);
            preferences.TryGetValue(TenantFeaturePreferences.Key(definition.Code), out var preference);
            if (BizConnect.PlatformTenant.Application.PlatformCatalog.ImplementedCatalog.Definition.Features.Any(f => f.Code == definition.Code && f.IsCore))
                return new EffectiveFeatureResponse(definition.FeatureId, definition.Code, definition.Name, subscription is not null,
                    "BASIC", null, null, null, true, subscription is not null && tenant.Status == TenantStatus.ACTIVE);
            return TenantFeaturePreferences.Resolve(definition, baseline.GetValueOrDefault(definition.FeatureId),
                activeOverride, preference, tenant.Status);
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
            // Serialize preference writes with lifecycle/subscription/override creation on this tenant.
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
            var value = enabled ? "true" : "false";
            if (preference is null)
            {
                preference = TenantSetting.Create(tenantId, key, value, TenantSettingValueType.BOOLEAN, at);
                dbContext.TenantSettings.Add(preference);
            }
            else
            {
                preference.Update(value, TenantSettingValueType.BOOLEAN, at);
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
        var overrideRows = (await dbContext.TenantQuotaOverrides.AsNoTracking().Include(item => item.Quota)
            .Where(item => item.TenantId == tenantId).ToArrayAsync(cancellationToken))
            .Where(item => item.IsEffectiveAt(at)).ToArray();
        var baseline = baselineRows.ToDictionary(item => item.QuotaId);
        var overrides = overrideRows.ToDictionary(item => item.QuotaId);
        var quotaIds = baseline.Keys.Concat(overrides.Keys).Distinct();
        var quotas = quotaIds.Select(quotaId =>
        {
            baseline.TryGetValue(quotaId, out var planQuota);
            overrides.TryGetValue(quotaId, out var tenantOverride);
            var definition = tenantOverride?.Quota ?? planQuota!.Quota;
            return new EffectiveQuotaResponse(quotaId, definition.Code, definition.Name, definition.Unit,
                tenantOverride?.LimitValue ?? planQuota!.LimitValue,
                tenantOverride is null ? "PLAN" : "OVERRIDE", tenantOverride?.OverrideId,
                tenantOverride?.EffectiveFrom, tenantOverride?.EffectiveTo);
        }).OrderBy(item => item.Code).ToArray();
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

    public Task<TenantLifecycleResponse> SuspendAsync(Guid tenantId, string reason, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken) =>
        ChangeLifecycleAsync(tenantId, tenant => tenant.Suspend(reason, actorId, now), now, requireActiveSubscription: false, blockUnfinishedExports: false, cancellationToken);

    public Task<TenantLifecycleResponse> ReactivateAsync(Guid tenantId, string reason, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken) =>
        ChangeLifecycleAsync(tenantId, tenant => tenant.Reactivate(reason, actorId, now), now, requireActiveSubscription: true, blockUnfinishedExports: false, cancellationToken);

    public Task<TenantLifecycleResponse> StartClosingAsync(Guid tenantId, string reason, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken) =>
        ChangeLifecycleAsync(tenantId, tenant => tenant.StartClosing(reason, actorId, now), now, requireActiveSubscription: false, blockUnfinishedExports: false, cancellationToken);

    public Task<TenantLifecycleResponse> CloseAsync(Guid tenantId, string reason, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken) =>
        ChangeLifecycleAsync(tenantId, tenant => tenant.Close(reason, actorId, now), now, requireActiveSubscription: false, blockUnfinishedExports: true, cancellationToken);

    public async Task<TenantExportPackageResponse> RequestExportAsync(Guid tenantId, Guid requesterId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var tenant = await LoadTenantWithLockAsync(tenantId, cancellationToken)
                ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
            if (tenant.Status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED or TenantStatus.CLOSING))
                throw new ConflictException($"Tenant cannot request an export while status is {tenant.Status}.");
            var entity = TenantExportPackage.Request(tenantId, requesterId, now);
            dbContext.TenantExportPackages.Add(entity);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return MapExport(entity);
        }
        catch { await transaction.RollbackAsync(CancellationToken.None); throw; }
    }

    public async Task<IReadOnlyList<TenantExportPackageResponse>> GetExportsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await EnsureTenantExistsAsync(tenantId, cancellationToken);
        var rows = await dbContext.TenantExportPackages.AsNoTracking().Where(item => item.TenantId == tenantId).ToArrayAsync(cancellationToken);
        return rows.OrderByDescending(item => item.CreatedAt).Select(MapExport).ToArray();
    }

    public async Task<TenantExportPackageResponse?> GetExportAsync(Guid tenantId, Guid exportPackageId, CancellationToken cancellationToken)
    {
        var entity = await dbContext.TenantExportPackages.AsNoTracking().SingleOrDefaultAsync(item => item.TenantId == tenantId && item.ExportPackageId == exportPackageId, cancellationToken);
        return entity is null ? null : MapExport(entity);
    }

    public async Task<TenantExportPackageResponse> StartExportGenerationAsync(Guid exportPackageId, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var tenantId = await dbContext.TenantExportPackages.AsNoTracking()
                .Where(item => item.ExportPackageId == exportPackageId)
                .Select(item => (Guid?)item.TenantId)
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException($"TenantExportPackage '{exportPackageId}' was not found.");
            var tenant = await LoadTenantWithLockAsync(tenantId, cancellationToken)
                ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
            if (tenant.Status == TenantStatus.CLOSED)
                throw new ConflictException("Export generation cannot start for a CLOSED Tenant.");
            var entity = await GetExportForUpdateAsync(exportPackageId, cancellationToken);
            entity.StartGenerating();
            await SaveDomainConflictAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return MapExport(entity);
        }
        catch { await transaction.RollbackAsync(CancellationToken.None); throw; }
    }

    public async Task<TenantExportPackageResponse> CompleteExportAsync(Guid exportPackageId, CompleteTenantExportPackage completion, CancellationToken cancellationToken)
    {
        var entity = await GetExportForUpdateAsync(exportPackageId, cancellationToken);
        entity.MarkReady(completion.ObjectKey, completion.ManifestChecksumSha256, completion.RecordCount, completion.GeneratedAt, completion.ExpiresAt);
        await SaveDomainConflictAsync(cancellationToken); return MapExport(entity);
    }

    public async Task<TenantExportPackageResponse> FailExportAsync(Guid exportPackageId, CancellationToken cancellationToken)
    {
        var entity = await GetExportForUpdateAsync(exportPackageId, cancellationToken);
        entity.MarkFailed(); await SaveDomainConflictAsync(cancellationToken); return MapExport(entity);
    }

    public async Task<TenantExportPackageResponse> MarkExportDownloadedAsync(Guid exportPackageId, CancellationToken cancellationToken)
    {
        var entity = await GetExportForUpdateAsync(exportPackageId, cancellationToken);
        entity.MarkDownloaded();
        await SaveDomainConflictAsync(cancellationToken);
        return MapExport(entity);
    }

    public async Task<TenantExportPackageResponse> ExpireExportAsync(Guid exportPackageId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var entity = await GetExportForUpdateAsync(exportPackageId, cancellationToken);
        entity.Expire(now);
        await SaveDomainConflictAsync(cancellationToken);
        return MapExport(entity);
    }

    private async Task<TenantLifecycleResponse> ChangeLifecycleAsync(Guid tenantId, Func<Tenant, bool> transition, DateTimeOffset now, bool requireActiveSubscription, bool blockUnfinishedExports, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var tenant = await LoadTenantWithLockAsync(tenantId, cancellationToken)
                ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
            if (requireActiveSubscription && CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, now) is null)
                throw new ConflictException("An ACTIVE subscription is required to reactivate the Tenant.");
            if (blockUnfinishedExports && await dbContext.TenantExportPackages.AnyAsync(
                item => item.TenantId == tenantId
                    && (item.Status == TenantExportPackageStatus.REQUESTED
                        || item.Status == TenantExportPackageStatus.GENERATING),
                cancellationToken))
            {
                throw new ConflictException("Tenant cannot close while an export is REQUESTED or GENERATING.");
            }
            var changed = transition(tenant);
            if (changed)
            {
                var owner = await dbContext.AssociationRegistrations.Where(r => r.ApprovedTenantId == tenantId)
                    .Select(r => r.SubmittedByAccountId).SingleAsync(cancellationToken);
                dbContext.OutboxMessages.Add(BizConnect.PlatformTenant.Application.Integration.AssociationAdminAccessRequest.Create(
                    tenant.Status == TenantStatus.ACTIVE
                        ? BizConnect.PlatformTenant.Application.Integration.IntegrationEventTypes.AssociationAdminAccessActivationRequested
                        : BizConnect.PlatformTenant.Application.Integration.IntegrationEventTypes.AssociationAdminAccessRevocationRequested,
                    owner, tenantId, now, tenant.Version));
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

    private static void ValidateOverrideTenant(Tenant tenant, DateTimeOffset effectiveFrom, DateTimeOffset now)
    {
        if (tenant.Status is TenantStatus.CLOSING or TenantStatus.CLOSED)
            throw new ConflictException($"Overrides cannot be created while Tenant status is {tenant.Status}.");
        if (tenant.Status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED))
            throw new ConflictException("Overrides require an ACTIVE or SUSPENDED Tenant.");
        if (effectiveFrom.ToUniversalTime() < now.ToUniversalTime())
            throw new ConflictException("Historical override creation is not allowed.");
        if (tenant.Status == TenantStatus.SUSPENDED && effectiveFrom.ToUniversalTime() <= now.ToUniversalTime())
            throw new ConflictException("A SUSPENDED Tenant can only receive a future override.");
    }

    private async Task EnsureTenantExistsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (!await dbContext.Tenants.AsNoTracking().AnyAsync(item => item.TenantId == tenantId, cancellationToken))
            throw new NotFoundException($"Tenant '{tenantId}' was not found.");
    }

    private async Task<TenantExportPackage> GetExportForUpdateAsync(Guid exportPackageId, CancellationToken cancellationToken) =>
        await dbContext.TenantExportPackages.SingleOrDefaultAsync(item => item.ExportPackageId == exportPackageId, cancellationToken)
        ?? throw new NotFoundException($"TenantExportPackage '{exportPackageId}' was not found.");

    private async Task SaveConflictAsync(string message, CancellationToken cancellationToken)
    {
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException exception) { throw new ConflictException(message, exception); }
    }

    private async Task SaveDomainConflictAsync(CancellationToken cancellationToken)
    {
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DomainValidationException exception) { throw new ConflictException(exception.Message, exception); }
        catch (DbUpdateException exception) { throw new ConflictException("Operation conflicts with current data.", exception); }
    }

    private static TenantFeatureOverrideResponse MapFeatureOverride(TenantFeatureOverride item, FeatureDefinition feature) =>
        new(item.OverrideId, item.TenantId, new FeatureSummaryResponse(feature.FeatureId, feature.Code, feature.Name), item.IsEnabled, item.Reason, item.EffectiveFrom, item.EffectiveTo, item.CreatedByAccountId, item.CreatedAt);
    private static TenantQuotaOverrideResponse MapQuotaOverride(TenantQuotaOverride item, QuotaDefinition quota) =>
        new(item.OverrideId, item.TenantId, new QuotaSummaryResponse(quota.QuotaId, quota.Code, quota.Name, quota.Unit), item.LimitValue, item.Reason, item.EffectiveFrom, item.EffectiveTo, item.CreatedByAccountId, item.CreatedAt);
    private static TenantUsageResponse MapUsage(TenantUsageSnapshot item, QuotaDefinition quota, decimal? limit) =>
        new(item.UsageSnapshotId, new QuotaSummaryResponse(quota.QuotaId, quota.Code, quota.Name, quota.Unit), item.UsageValue, limit,
            limit.HasValue && limit.Value != 0 ? item.UsageValue / limit.Value * 100m : null, item.PeriodStart, item.PeriodEnd, item.CapturedAt);
    private static TenantLifecycleResponse MapLifecycle(Tenant tenant, bool already) =>
        new(tenant.TenantId, tenant.Status, tenant.ActivatedAt, tenant.ClosedAt, tenant.UpdatedAt, tenant.Version, already);
    private static TenantExportPackageResponse MapExport(TenantExportPackage item) =>
        new(item.ExportPackageId, item.TenantId, item.RequestedByAccountId, item.Status,
            item.Status is TenantExportPackageStatus.READY or TenantExportPackageStatus.DOWNLOADED && item.ObjectKey is not null,
            item.ObjectKey, item.ManifestChecksumSha256, item.RecordCount, item.GeneratedAt, item.ExpiresAt, item.CreatedAt);
}
