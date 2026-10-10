using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.PlatformCatalog;

public interface IPlatformCatalogService
{
    Task<PlatformPlanDetailResponse> GetAdminPlanAsync(Guid planId, CancellationToken cancellationToken);
    Task DeleteDefinitionAsync(Guid id, bool feature, CancellationToken ct);
    Task<IReadOnlyList<PlatformPlanListItemResponse>> GetApplicantPlansAsync(
        CancellationToken cancellationToken);

    Task<PlatformPlanDetailResponse> GetApplicantPlanAsync(
        Guid planId,
        CancellationToken cancellationToken);

    Task<PlatformPlanResponse> CreatePlanAsync(
        CreatePlatformPlanRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PlatformPlanResponse>> GetPlansAsync(
        CatalogStatus? status,
        CancellationToken cancellationToken);

    Task<PlatformPlanResponse> UpdatePlanAsync(
        Guid planId,
        UpdatePlatformPlanRequest request,
        CancellationToken cancellationToken);

    Task<PlanVersionResponse> CreatePlanVersionAsync(
        Guid planId,
        CreatePlanVersionRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<FeatureDefinitionResponse>> GetFeaturesAsync(
        CatalogStatus? status,
        CancellationToken cancellationToken);

    Task<FeatureDefinitionResponse> CreateFeatureAsync(
        CreateFeatureDefinitionRequest request,
        CancellationToken cancellationToken);

    Task<FeatureDefinitionResponse> UpdateFeatureAsync(
        Guid featureId,
        UpdateFeatureDefinitionRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<QuotaDefinitionResponse>> GetQuotasAsync(
        CancellationToken cancellationToken);

    Task<QuotaDefinitionResponse> CreateQuotaAsync(
        CreateQuotaDefinitionRequest request,
        CancellationToken cancellationToken);

    Task<QuotaDefinitionResponse> UpdateQuotaAsync(
        Guid quotaId,
        UpdateQuotaDefinitionRequest request,
        CancellationToken cancellationToken);
}
