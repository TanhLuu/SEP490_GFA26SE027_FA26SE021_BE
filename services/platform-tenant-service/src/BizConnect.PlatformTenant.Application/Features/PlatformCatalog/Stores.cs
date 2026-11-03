using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public interface IPlanCatalogStore
{
    Task<PlatformPlan?> GetPlanWithVersionsAsync(Guid planId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlatformPlan>> GetActivePlansWithVersionsAsync(CancellationToken cancellationToken);
    Task<PlatformPlan?> GetActivePlanWithVersionsAsync(Guid planId, CancellationToken cancellationToken);
    Task<PlatformPlan?> GetPlanForUpdateAsync(Guid planId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlatformPlan>> GetPlansAsync(CatalogStatus? status, CancellationToken cancellationToken);
    Task<bool> PlanCodeExistsAsync(string code, CancellationToken cancellationToken);
    Task<PlanVersion?> GetPlanVersionWithDetailsAsync(Guid planVersionId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlanVersion>> VersionsAsync(Guid planId, bool details, CancellationToken ct);
}

public interface IFeatureCatalogStore
{
    Task<IReadOnlyList<FeatureDefinition>> GetFeaturesAsync(CatalogStatus? status, CancellationToken cancellationToken);
    Task<FeatureDefinition?> GetFeatureForUpdateAsync(Guid featureId, CancellationToken cancellationToken);
    Task<IReadOnlyList<FeatureDefinition>> GetFeaturesByIdsAsync(IReadOnlyCollection<Guid> featureIds, CancellationToken cancellationToken);
    Task<bool> FeatureCodeExistsAsync(string code, CancellationToken cancellationToken);
    Task<bool> ReferencedAsync(Guid id, CancellationToken ct);
}

public interface IQuotaCatalogStore
{
    Task<IReadOnlyList<QuotaDefinition>> GetQuotasAsync(CancellationToken cancellationToken);
    Task<QuotaDefinition?> GetQuotaForUpdateAsync(Guid quotaId, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuotaDefinition>> GetQuotasByIdsAsync(IReadOnlyCollection<Guid> quotaIds, CancellationToken cancellationToken);
    Task<bool> QuotaCodeExistsAsync(string code, CancellationToken cancellationToken);
    Task<bool> ReferencedAsync(Guid id, CancellationToken ct);
}

public interface ICatalogWriteStore
{
    Task AddPlanAsync(PlatformPlan plan, CancellationToken cancellationToken);
    Task AddFeatureAsync(FeatureDefinition feature, CancellationToken cancellationToken);
    Task AddQuotaAsync(QuotaDefinition quota, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task InTransactionAsync(Func<Task> work, bool serializeDefinitions, string conflict, CancellationToken ct);
    Task<PlatformPlan?> LockPlanAsync(Guid id, CancellationToken ct);
    void Add(object entity);
    void Remove(object entity);
    Task SaveDeletionAsync(CancellationToken ct);
}
