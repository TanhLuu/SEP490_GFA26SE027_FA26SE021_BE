using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.PlatformCatalog;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class PlatformCatalogRepository(PlatformTenantDbContext dbContext)
    : IPlatformCatalogRepository
{
    public Task<PlatformPlan?> GetPlanWithVersionsAsync(Guid planId, CancellationToken cancellationToken) =>
        PlanDetailsQuery().AsSplitQuery().SingleOrDefaultAsync(plan => plan.PlanId == planId, cancellationToken);

    public async Task DeleteDefinitionAsync(Guid id, bool feature, CancellationToken ct)
    {
        if (feature)
        {
            var entity = await dbContext.FeatureDefinitions.SingleOrDefaultAsync(f => f.FeatureId == id, ct)
                ?? throw new NotFoundException("Feature definition was not found.");
            if (ImplementedCatalog.Definition.Features.Any(f => f.Code == entity.Code && f.IsCore))
                throw new ApplicationValidationException("Basic membership access cannot be deleted. Configure its quota instead.");
            if (await dbContext.PlanVersionFeatures.AnyAsync(f => f.FeatureId == id, ct) ||
                await dbContext.TenantFeatureOverrides.AnyAsync(f => f.FeatureId == id, ct))
                throw new ConflictException("A referenced feature must be retained for subscription history; mark it INACTIVE instead.");
            dbContext.FeatureDefinitions.Remove(entity);
        }
        else
        {
            var entity = await dbContext.QuotaDefinitions.SingleOrDefaultAsync(q => q.QuotaId == id, ct)
                ?? throw new NotFoundException("Quota definition was not found.");
            if (await dbContext.PlanVersionQuotas.AnyAsync(q => q.QuotaId == id, ct) ||
                await dbContext.TenantQuotaOverrides.AnyAsync(q => q.QuotaId == id, ct) ||
                await dbContext.TenantUsageSnapshots.AnyAsync(q => q.QuotaId == id, ct))
                throw new ConflictException("A referenced quota must be retained for subscription and usage history.");
            dbContext.QuotaDefinitions.Remove(entity);
        }
        try { await dbContext.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ConflictException("The definition was referenced concurrently and cannot be deleted."); }
    }
    public async Task<IReadOnlyList<PlatformPlan>> GetActivePlansWithVersionsAsync(
        CancellationToken cancellationToken) =>
        await dbContext.PlatformPlans
            .AsNoTracking()
            .Where(plan => plan.Status == CatalogStatus.ACTIVE)
            .Include(plan => plan.Versions)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

    public Task<PlatformPlan?> GetActivePlanWithVersionsAsync(
        Guid planId,
        CancellationToken cancellationToken) =>
        PlanDetailsQuery()
            .AsSplitQuery()
            .SingleOrDefaultAsync(
                plan => plan.PlanId == planId && plan.Status == CatalogStatus.ACTIVE,
                cancellationToken);

    public Task<PlatformPlan?> GetPlanForUpdateAsync(
        Guid planId,
        CancellationToken cancellationToken) =>
        dbContext.PlatformPlans.SingleOrDefaultAsync(
            plan => plan.PlanId == planId,
            cancellationToken);

    public async Task<IReadOnlyList<PlatformPlan>> GetPlansAsync(
        CatalogStatus? status,
        CancellationToken cancellationToken)
    {
        var query = PlanDetailsQuery().AsSplitQuery();
        if (status.HasValue)
        {
            query = query.Where(plan => plan.Status == status.Value);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public Task<bool> PlanCodeExistsAsync(string code, CancellationToken cancellationToken) =>
        dbContext.PlatformPlans.AnyAsync(plan => plan.Code == code, cancellationToken);

    public async Task AddPlanAsync(PlatformPlan plan, CancellationToken cancellationToken)
    {
        dbContext.PlatformPlans.Add(plan);
        await SaveCreateAsync("A platform plan with the same code already exists.", cancellationToken);
    }

    public async Task SaveConfiguredPlanAsync(PlatformPlan plan, bool creating,
        PlanConfigurationRequest configuration, DateTimeOffset now, CancellationToken ct)
    {
        ImplementedCatalog.ValidateConfiguration(configuration, now);
        await using var tx = await dbContext.Database.BeginTransactionAsync(ct);
        try
        {
            // Serialize lazy creation of canonical definitions with other configured-plan saves.
            if (dbContext.Database.IsNpgsql())
                await dbContext.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(748218731)", ct);
            if (creating) dbContext.PlatformPlans.Add(plan);
            else if (await GetPlanWithWriteLockAsync(plan.PlanId, ct) is null)
                throw new NotFoundException("Platform plan was not found.");
            var versions = await dbContext.PlanVersions.Where(v => v.PlanId == plan.PlanId)
                .Include(v => v.Features).ThenInclude(f => f.Feature)
                .Include(v => v.Quotas).ThenInclude(q => q.Quota).AsSplitQuery().ToListAsync(ct);
            var previous = versions.OrderByDescending(v => v.VersionNo).FirstOrDefault();
            if (!creating && configuration.ExpectedPlanVersionId != previous?.PlanVersionId)
                throw new ConflictException("The package configuration has changed. Reload before editing.");
            if (previous is not null && configuration.BillingPeriod != previous.BillingPeriod)
                throw new ApplicationValidationException("The billing period of an established package cannot be changed. Create a separate package for a different period.");

            var features = await dbContext.FeatureDefinitions.ToListAsync(ct);
            var quotas = await dbContext.QuotaDefinitions.ToListAsync(ct);
            var selected = new List<Guid>();
            var limits = new List<(Guid QuotaId, decimal LimitValue)>();
            foreach (var item in configuration.Features)
            {
                var definition = ImplementedCatalog.Definition.Features.Single(f => f.Code == item.Code);
                var feature = features.SingleOrDefault(f => f.Code == item.Code);
                if (feature is null)
                {
                    feature = FeatureDefinition.Create(definition.Code, definition.Name, definition.Description, CatalogStatus.ACTIVE);
                    dbContext.FeatureDefinitions.Add(feature);
                    features.Add(feature);
                }
                if (feature.Status != CatalogStatus.ACTIVE)
                    throw new ApplicationValidationException("An inactive feature cannot be selected for a new configuration.");
                selected.Add(feature.FeatureId);
                foreach (var limit in item.Quotas)
                {
                    var supported = ImplementedCatalog.Definition.Quotas.Single(q => q.Code == limit.Code);
                    var quota = quotas.SingleOrDefault(q => q.Code == limit.Code);
                    if (quota is null)
                    {
                        quota = QuotaDefinition.Create(supported.Code, supported.Name, supported.Unit, supported.Description);
                        dbContext.QuotaDefinitions.Add(quota);
                        quotas.Add(quota);
                    }
                    limits.Add((quota.QuotaId, limit.LimitValue));
                }
            }
            // A metadata/status-only edit must not replace a purchased snapshot or publish a duplicate.
            var modelPolicy = configuration.AiModels ?? previous?.AiModels;
            var same = previous is not null && previous.PriceAmount == configuration.PriceAmount &&
                previous.BillingPeriod == configuration.BillingPeriod &&
                (previous.AiModels ?? []).SequenceEqual(modelPolicy ?? []) &&
                previous.Features.Select(f => f.FeatureId).ToHashSet().SetEquals(selected) &&
                previous.Quotas.Select(q => (q.QuotaId, q.LimitValue)).ToHashSet().SetEquals(limits) &&
                (configuration.EffectiveFrom is null || configuration.EffectiveFrom == previous.EffectiveFrom) &&
                configuration.EffectiveTo == previous.EffectiveTo;
            if (!same)
            {
                if (configuration.Features.Any(f => f.Code == "AI_ACCESS") && (modelPolicy is null || modelPolicy.Count == 0))
                    throw new ApplicationValidationException("Select AI models for the new package configuration.");
                var start = configuration.EffectiveFrom ?? now;
                if (previous is not null)
                {
                    if (start <= previous.EffectiveFrom)
                        throw new ConflictException("The new configuration must start after the latest configuration, without overlap.");
                    previous.SupersedeAt(start);
                }
                var version = PlanVersion.Create(plan.PlanId, checked((previous?.VersionNo ?? 0) + 1),
                    configuration.PriceAmount, configuration.BillingPeriod, start, configuration.EffectiveTo,
                    now, selected, limits, modelPolicy);
                dbContext.PlanVersions.Add(version);
            }
            await dbContext.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException exception)
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw new ConflictException("The package conflicts with concurrently saved catalog data.", exception);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<IReadOnlyList<FeatureDefinition>> GetFeaturesAsync(
        CatalogStatus? status,
        CancellationToken cancellationToken)
    {
        var query = dbContext.FeatureDefinitions.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(feature => feature.Status == status.Value);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public Task<FeatureDefinition?> GetFeatureForUpdateAsync(
        Guid featureId,
        CancellationToken cancellationToken) =>
        dbContext.FeatureDefinitions.SingleOrDefaultAsync(
            feature => feature.FeatureId == featureId,
            cancellationToken);

    public async Task<IReadOnlyList<FeatureDefinition>> GetFeaturesByIdsAsync(
        IReadOnlyCollection<Guid> featureIds,
        CancellationToken cancellationToken)
    {
        if (featureIds.Count == 0)
        {
            return [];
        }

        return await dbContext.FeatureDefinitions
            .AsNoTracking()
            .Where(feature => featureIds.Contains(feature.FeatureId))
            .ToListAsync(cancellationToken);
    }

    public Task<bool> FeatureCodeExistsAsync(string code, CancellationToken cancellationToken) =>
        dbContext.FeatureDefinitions.AnyAsync(feature => feature.Code == code, cancellationToken);

    public async Task AddFeatureAsync(
        FeatureDefinition feature,
        CancellationToken cancellationToken)
    {
        dbContext.FeatureDefinitions.Add(feature);
        await SaveCreateAsync("A feature with the same code already exists.", cancellationToken);
    }

    public async Task<IReadOnlyList<QuotaDefinition>> GetQuotasAsync(
        CancellationToken cancellationToken) =>
        await dbContext.QuotaDefinitions.AsNoTracking().ToListAsync(cancellationToken);

    public Task<QuotaDefinition?> GetQuotaForUpdateAsync(
        Guid quotaId,
        CancellationToken cancellationToken) =>
        dbContext.QuotaDefinitions.SingleOrDefaultAsync(
            quota => quota.QuotaId == quotaId,
            cancellationToken);

    public async Task<IReadOnlyList<QuotaDefinition>> GetQuotasByIdsAsync(
        IReadOnlyCollection<Guid> quotaIds,
        CancellationToken cancellationToken)
    {
        if (quotaIds.Count == 0)
        {
            return [];
        }

        return await dbContext.QuotaDefinitions
            .AsNoTracking()
            .Where(quota => quotaIds.Contains(quota.QuotaId))
            .ToListAsync(cancellationToken);
    }

    public Task<bool> QuotaCodeExistsAsync(string code, CancellationToken cancellationToken) =>
        dbContext.QuotaDefinitions.AnyAsync(quota => quota.Code == code, cancellationToken);

    public async Task AddQuotaAsync(QuotaDefinition quota, CancellationToken cancellationToken)
    {
        dbContext.QuotaDefinitions.Add(quota);
        await SaveCreateAsync("A quota with the same code already exists.", cancellationToken);
    }

    public async Task AddPlanVersionAtomicAsync(
        PlanVersion planVersion,
        CancellationToken cancellationToken,
        bool assignVersionNumber = false)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var plan = await GetPlanWithWriteLockAsync(
                planVersion.PlanId,
                cancellationToken);
            if (plan is null)
            {
                throw new NotFoundException(
                    $"Platform plan '{planVersion.PlanId}' was not found.");
            }

            var versions = await dbContext.PlanVersions
                .Where(version => version.PlanId == planVersion.PlanId)
                .ToListAsync(cancellationToken);

            var established = versions.OrderByDescending(version => version.VersionNo).FirstOrDefault();
            if (established is not null && established.BillingPeriod != planVersion.BillingPeriod)
                throw new ApplicationValidationException("The billing period of an established package cannot be changed. Create a separate package for a different period.");

            if (assignVersionNumber)
                planVersion.AssignNewVersionNumber(checked((versions.Count == 0 ? 0 : versions.Max(v => v.VersionNo)) + 1));

            if (versions.Any(version => version.VersionNo == planVersion.VersionNo))
            {
                throw new ConflictException(
                    $"Version {planVersion.VersionNo} already exists for platform plan '{planVersion.PlanId}'.");
            }

            var predecessor = versions
                .OrderByDescending(version => version.EffectiveFrom)
                .FirstOrDefault();
            if (predecessor is not null)
            {
                if (planVersion.EffectiveFrom <= predecessor.EffectiveFrom)
                {
                    throw new ConflictException(
                        "A successor EffectiveFrom must be later than the latest PlanVersion EffectiveFrom. Historical versions are not reordered.");
                }

                if (predecessor.EffectiveTo.HasValue)
                {
                    if (planVersion.EffectiveFrom < predecessor.EffectiveTo.Value)
                    {
                        throw new ConflictException(
                            "The effective period overlaps the latest PlanVersion.");
                    }
                }
                else
                {
                    predecessor.CloseAt(planVersion.EffectiveFrom);
                }
            }

            dbContext.PlanVersions.Add(planVersion);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (ConflictException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
        catch (DomainValidationException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new ConflictException(
                "The predecessor PlanVersion could not be closed for this successor.",
                exception);
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new ConflictException(
                "The PlanVersion conflicts with existing catalog data.",
                exception);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public Task<PlanVersion?> GetPlanVersionWithDetailsAsync(
        Guid planVersionId,
        CancellationToken cancellationToken) =>
        dbContext.PlanVersions
            .AsNoTracking()
            .Include(version => version.Features)
                .ThenInclude(mapping => mapping.Feature)
            .Include(version => version.Quotas)
                .ThenInclude(mapping => mapping.Quota)
            .AsSplitQuery()
            .SingleOrDefaultAsync(
                version => version.PlanVersionId == planVersionId,
                cancellationToken);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<PlatformPlan> PlanDetailsQuery() =>
        dbContext.PlatformPlans
            .AsNoTracking()
            .Include(plan => plan.Versions)
                .ThenInclude(version => version.Features)
                    .ThenInclude(mapping => mapping.Feature)
            .Include(plan => plan.Versions)
                .ThenInclude(version => version.Quotas)
                    .ThenInclude(mapping => mapping.Quota);

    private Task<PlatformPlan?> GetPlanWithWriteLockAsync(
        Guid planId,
        CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsNpgsql())
        {
            return dbContext.PlatformPlans.SingleOrDefaultAsync(
                plan => plan.PlanId == planId,
                cancellationToken);
        }

        return dbContext.PlatformPlans
            .FromSqlInterpolated(
                $"SELECT * FROM platform_plans WHERE plan_id = {planId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
    }

    private async Task SaveCreateAsync(
        string conflictMessage,
        CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            throw new ConflictException(conflictMessage, exception);
        }
    }
}
