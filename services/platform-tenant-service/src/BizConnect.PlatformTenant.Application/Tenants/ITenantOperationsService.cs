namespace BizConnect.PlatformTenant.Application.Tenants;

public interface ITenantOperationsService
{
    Task<TenantLifecycleResponse> ChangeSuspensionAsync(Guid tenantId, bool suspend, TenantSuspensionRequest request, CancellationToken ct);

    Task<EffectiveEntitlementsResponse> GetEffectiveFeaturesAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<EffectiveEntitlementsResponse> GetFeatureSettingsAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<EffectiveFeatureResponse> SetFeaturePreferenceAsync(Guid tenantId, string featureCode, UpdateTenantFeaturePreferenceRequest request, CancellationToken cancellationToken);
    Task<EffectiveQuotasResponse> GetEffectiveQuotasAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantUsageResponse>> GetUsageAsync(Guid tenantId, Guid? quotaId, DateTimeOffset? periodStart, DateTimeOffset? periodEnd, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> ReactivateAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> StartClosingAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> CloseAsync(Guid tenantId, CancellationToken cancellationToken);
}

public interface ITenantUsageRecorder
{
    Task<TenantUsageResponse> RecordAsync(RecordTenantUsageSnapshot snapshot, CancellationToken cancellationToken);
}
