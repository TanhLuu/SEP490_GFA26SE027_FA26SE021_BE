using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface IPlatformCatalogRepository
{
    Task<IReadOnlyList<PlatformPlan>> GetActivePlansWithVersionsAsync(
        CancellationToken cancellationToken);

    Task<PlatformPlan?> GetActivePlanWithVersionsAsync(
        Guid planId,
        CancellationToken cancellationToken);

    Task<PlatformPlan?> GetPlanForUpdateAsync(Guid planId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PlatformPlan>> GetPlansAsync(
        CatalogStatus? status,
        CancellationToken cancellationToken);

    Task<bool> PlanCodeExistsAsync(string code, CancellationToken cancellationToken);

    Task AddPlanAsync(PlatformPlan plan, CancellationToken cancellationToken);

    Task<IReadOnlyList<FeatureDefinition>> GetFeaturesAsync(
        CatalogStatus? status,
        CancellationToken cancellationToken);

    Task<FeatureDefinition?> GetFeatureForUpdateAsync(
        Guid featureId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<FeatureDefinition>> GetFeaturesByIdsAsync(
        IReadOnlyCollection<Guid> featureIds,
        CancellationToken cancellationToken);

    Task<bool> FeatureCodeExistsAsync(string code, CancellationToken cancellationToken);

    Task AddFeatureAsync(FeatureDefinition feature, CancellationToken cancellationToken);

    Task<IReadOnlyList<QuotaDefinition>> GetQuotasAsync(CancellationToken cancellationToken);

    Task<QuotaDefinition?> GetQuotaForUpdateAsync(Guid quotaId, CancellationToken cancellationToken);

    Task<IReadOnlyList<QuotaDefinition>> GetQuotasByIdsAsync(
        IReadOnlyCollection<Guid> quotaIds,
        CancellationToken cancellationToken);

    Task<bool> QuotaCodeExistsAsync(string code, CancellationToken cancellationToken);

    Task AddQuotaAsync(QuotaDefinition quota, CancellationToken cancellationToken);

    Task AddPlanVersionAtomicAsync(
        PlanVersion planVersion,
        CancellationToken cancellationToken);

    Task<PlanVersion?> GetPlanVersionWithDetailsAsync(
        Guid planVersionId,
        CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
