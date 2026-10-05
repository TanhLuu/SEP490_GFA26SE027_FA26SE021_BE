namespace BizConnect.PlatformTenant.Application.Tenants;

public interface ITenantOperationsService
{
    Task<TenantFeatureOverrideResponse> CreateFeatureOverrideAsync(Guid tenantId, CreateFeatureOverrideRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantFeatureOverrideResponse>> GetFeatureOverridesAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<TenantFeatureOverrideResponse> ExpireFeatureOverrideAsync(Guid tenantId, Guid overrideId, CancellationToken cancellationToken);
    Task<TenantQuotaOverrideResponse> CreateQuotaOverrideAsync(Guid tenantId, CreateQuotaOverrideRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantQuotaOverrideResponse>> GetQuotaOverridesAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<TenantQuotaOverrideResponse> ExpireQuotaOverrideAsync(Guid tenantId, Guid overrideId, CancellationToken cancellationToken);
    Task<EffectiveEntitlementsResponse> GetEffectiveFeaturesAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<EffectiveEntitlementsResponse> GetFeatureSettingsAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<EffectiveFeatureResponse> SetFeaturePreferenceAsync(Guid tenantId, string featureCode, UpdateTenantFeaturePreferenceRequest request, CancellationToken cancellationToken);
    Task<EffectiveQuotasResponse> GetEffectiveQuotasAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantUsageResponse>> GetUsageAsync(Guid tenantId, Guid? quotaId, DateTimeOffset? periodStart, DateTimeOffset? periodEnd, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> SuspendAsync(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> ReactivateAsync(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> StartClosingAsync(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> CloseAsync(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse> RequestExportAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantExportPackageResponse>> GetExportsAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse> GetExportAsync(Guid tenantId, Guid exportPackageId, CancellationToken cancellationToken);
}

public interface ITenantUsageRecorder
{
    Task<TenantUsageResponse> RecordAsync(RecordTenantUsageSnapshot snapshot, CancellationToken cancellationToken);
}

public interface ITenantExportProcessor
{
    Task<TenantExportPackageResponse> StartAsync(Guid exportPackageId, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse> CompleteAsync(Guid exportPackageId, CompleteTenantExportPackage completion, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse> FailAsync(Guid exportPackageId, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse> MarkDownloadedAsync(Guid exportPackageId, CancellationToken cancellationToken);
    Task<TenantExportPackageResponse> ExpireAsync(Guid exportPackageId, CancellationToken cancellationToken);
}
