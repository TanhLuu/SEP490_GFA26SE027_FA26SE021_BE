using BizConnect.PlatformTenant.Application.Tenants;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface ITenantOperationsRepository
{
    Task<TenantFeatureOverrideResponse> CreateFeatureOverrideAsync(Guid tenantId, CreateFeatureOverrideRequest request, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantFeatureOverrideResponse>> GetFeatureOverridesAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<TenantFeatureOverrideResponse> ExpireFeatureOverrideAsync(Guid tenantId, Guid overrideId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<TenantQuotaOverrideResponse> CreateQuotaOverrideAsync(Guid tenantId, CreateQuotaOverrideRequest request, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantQuotaOverrideResponse>> GetQuotaOverridesAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<TenantQuotaOverrideResponse> ExpireQuotaOverrideAsync(Guid tenantId, Guid overrideId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<EffectiveEntitlementsResponse> GetEffectiveFeaturesAsync(Guid tenantId, DateTimeOffset at, CancellationToken cancellationToken);
    Task<EffectiveFeatureResponse> SetFeaturePreferenceAsync(Guid tenantId, string featureCode, bool enabled, DateTimeOffset at, CancellationToken cancellationToken);
    Task<EffectiveQuotasResponse> GetEffectiveQuotasAsync(Guid tenantId, DateTimeOffset at, CancellationToken cancellationToken);
    Task<TenantUsageResponse> RecordUsageAsync(RecordTenantUsageSnapshot snapshot, DateTimeOffset now, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantUsageResponse>> GetUsageAsync(Guid tenantId, Guid? quotaId, DateTimeOffset? periodStart, DateTimeOffset? periodEnd, DateTimeOffset now, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> SuspendAsync(Guid tenantId, string reason, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> ReactivateAsync(Guid tenantId, string reason, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> StartClosingAsync(Guid tenantId, string reason, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> CloseAsync(Guid tenantId, string reason, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse> RequestExportAsync(Guid tenantId, Guid requesterId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantExportPackageResponse>> GetExportsAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse?> GetExportAsync(Guid tenantId, Guid exportPackageId, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse> StartExportGenerationAsync(Guid exportPackageId, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse> CompleteExportAsync(Guid exportPackageId, CompleteTenantExportPackage completion, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse> FailExportAsync(Guid exportPackageId, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse> MarkExportDownloadedAsync(Guid exportPackageId, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse> ExpireExportAsync(Guid exportPackageId, DateTimeOffset now, CancellationToken cancellationToken);
}
