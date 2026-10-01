using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class PlatformCatalogRepository(PlatformTenantDbContext dbContext)
    : IPlatformCatalogRepository
{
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
        var query = dbContext.PlatformPlans.AsNoTracking();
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
        CancellationToken cancellationToken)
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
