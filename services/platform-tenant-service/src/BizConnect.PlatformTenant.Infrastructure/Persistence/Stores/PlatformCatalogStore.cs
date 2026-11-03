using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class PlatformCatalogStore(PlatformTenantDbContext dbContext) : IPlanCatalogStore, IFeatureCatalogStore, IQuotaCatalogStore, ICatalogWriteStore
{
    public Task<PlatformPlan?> GetPlanWithVersionsAsync(Guid planId, CancellationToken cancellationToken) => PlanDetailsQuery().AsSplitQuery().SingleOrDefaultAsync(plan => plan.PlanId == planId, cancellationToken);
    public async Task<IReadOnlyList<PlatformPlan>> GetActivePlansWithVersionsAsync(CancellationToken cancellationToken) => await dbContext.PlatformPlans.AsNoTracking().Where(plan => plan.Status == CatalogStatus.ACTIVE).Include(plan => plan.Versions).AsSplitQuery().ToListAsync(cancellationToken);
    public Task<PlatformPlan?> GetActivePlanWithVersionsAsync(Guid planId, CancellationToken cancellationToken) => PlanDetailsQuery().AsSplitQuery().SingleOrDefaultAsync(plan => plan.PlanId == planId && plan.Status == CatalogStatus.ACTIVE, cancellationToken);
    public Task<PlatformPlan?> GetPlanForUpdateAsync(Guid planId, CancellationToken cancellationToken) => dbContext.PlatformPlans.SingleOrDefaultAsync(plan => plan.PlanId == planId, cancellationToken);
    public async Task<IReadOnlyList<PlatformPlan>> GetPlansAsync(CatalogStatus? status, CancellationToken cancellationToken)
    {
        var query = PlanDetailsQuery().AsSplitQuery();
        if (status.HasValue)
        {
            query = query.Where(plan => plan.Status == status.Value);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public Task<bool> PlanCodeExistsAsync(string code, CancellationToken cancellationToken) => dbContext.PlatformPlans.AnyAsync(plan => plan.Code == code, cancellationToken);
    public Task<PlanVersion?> GetPlanVersionWithDetailsAsync(Guid planVersionId, CancellationToken cancellationToken) => dbContext.PlanVersions.AsNoTracking().Include(version => version.Features).ThenInclude(mapping => mapping.Feature).Include(version => version.Quotas).ThenInclude(mapping => mapping.Quota).AsSplitQuery().SingleOrDefaultAsync(version => version.PlanVersionId == planVersionId, cancellationToken);
    public async Task<IReadOnlyList<FeatureDefinition>> GetFeaturesAsync(CatalogStatus? status, CancellationToken cancellationToken)
    {
        var query = dbContext.FeatureDefinitions.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(feature => feature.Status == status.Value);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public Task<FeatureDefinition?> GetFeatureForUpdateAsync(Guid featureId, CancellationToken cancellationToken) => dbContext.FeatureDefinitions.SingleOrDefaultAsync(feature => feature.FeatureId == featureId, cancellationToken);
    public async Task<IReadOnlyList<FeatureDefinition>> GetFeaturesByIdsAsync(IReadOnlyCollection<Guid> featureIds, CancellationToken cancellationToken)
    {
        if (featureIds.Count == 0)
        {
            return[];
        }

        return await dbContext.FeatureDefinitions.AsNoTracking().Where(feature => featureIds.Contains(feature.FeatureId)).ToListAsync(cancellationToken);
    }

    public Task<bool> FeatureCodeExistsAsync(string code, CancellationToken cancellationToken) => dbContext.FeatureDefinitions.AnyAsync(feature => feature.Code == code, cancellationToken);
    public async Task<IReadOnlyList<QuotaDefinition>> GetQuotasAsync(CancellationToken cancellationToken) => await dbContext.QuotaDefinitions.AsNoTracking().ToListAsync(cancellationToken);
    public Task<QuotaDefinition?> GetQuotaForUpdateAsync(Guid quotaId, CancellationToken cancellationToken) => dbContext.QuotaDefinitions.SingleOrDefaultAsync(quota => quota.QuotaId == quotaId, cancellationToken);
    public async Task<IReadOnlyList<QuotaDefinition>> GetQuotasByIdsAsync(IReadOnlyCollection<Guid> quotaIds, CancellationToken cancellationToken)
    {
        if (quotaIds.Count == 0)
        {
            return[];
        }

        return await dbContext.QuotaDefinitions.AsNoTracking().Where(quota => quotaIds.Contains(quota.QuotaId)).ToListAsync(cancellationToken);
    }

    public Task<bool> QuotaCodeExistsAsync(string code, CancellationToken cancellationToken) => dbContext.QuotaDefinitions.AnyAsync(quota => quota.Code == code, cancellationToken);
    public async Task AddPlanAsync(PlatformPlan plan, CancellationToken cancellationToken)
    {
        dbContext.PlatformPlans.Add(plan);
        await SaveCreateAsync("A platform plan with the same code already exists.", cancellationToken);
    }

    public async Task AddFeatureAsync(FeatureDefinition feature, CancellationToken cancellationToken)
    {
        dbContext.FeatureDefinitions.Add(feature);
        await SaveCreateAsync("A feature with the same code already exists.", cancellationToken);
    }

    public async Task AddQuotaAsync(QuotaDefinition quota, CancellationToken cancellationToken)
    {
        dbContext.QuotaDefinitions.Add(quota);
        await SaveCreateAsync("A quota with the same code already exists.", cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<PlatformPlan> PlanDetailsQuery() => dbContext.PlatformPlans.AsNoTracking().Include(plan => plan.Versions).ThenInclude(version => version.Features).ThenInclude(mapping => mapping.Feature).Include(plan => plan.Versions).ThenInclude(version => version.Quotas).ThenInclude(mapping => mapping.Quota);
    private async Task SaveCreateAsync(string conflictMessage, CancellationToken cancellationToken)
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

    public Task<PlatformPlan?> LockPlanAsync(Guid planId, CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsNpgsql())
        {
            return dbContext.PlatformPlans.SingleOrDefaultAsync(plan => plan.PlanId == planId, cancellationToken);
        }

        return dbContext.PlatformPlans.FromSqlInterpolated($"SELECT * FROM platform_plans WHERE plan_id = {planId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PlanVersion>> VersionsAsync(Guid planId, bool details, CancellationToken ct)
    {
        var query = dbContext.PlanVersions.Where(v => v.PlanId == planId);
        if (details)
            query = query.Include(v => v.Features).ThenInclude(f => f.Feature).Include(v => v.Quotas).ThenInclude(q => q.Quota).AsSplitQuery();
        return await query.ToListAsync(ct);
    }

    Task<bool> IFeatureCatalogStore.ReferencedAsync(Guid id, CancellationToken ct) => dbContext.PlanVersionFeatures.AnyAsync(f => f.FeatureId == id, ct);
    Task<bool> IQuotaCatalogStore.ReferencedAsync(Guid id, CancellationToken ct) => dbContext.PlanVersionQuotas.AnyAsync(q => q.QuotaId == id, ct);
    public void Add(object entity) => dbContext.Add(entity);
    public void Remove(object entity) => dbContext.Remove(entity);
    public async Task InTransactionAsync(Func<Task> work, bool serializeDefinitions, string conflict, CancellationToken ct)
    {
        await using var tx = await dbContext.Database.BeginTransactionAsync(ct);
        try
        {
            // Serialize lazy creation of canonical definitions with other configured-plan saves.
            if (serializeDefinitions && dbContext.Database.IsNpgsql())
                await dbContext.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(748218731)", ct);
            await work();
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException exception)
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

    public async Task SaveDeletionAsync(CancellationToken ct)
    {
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("The definition was referenced concurrently and cannot be deleted.");
        }
    }
}
