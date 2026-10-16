using BizConnect.PlatformTenant.Application.Tenants;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface ITenantOperationsRepository
{
    Task<TenantLifecycleResponse> ChangeSuspensionAsync(Guid tenantId, Guid actorId, bool suspend, TenantSuspensionRequest request, DateTimeOffset now, CancellationToken ct);

    Task<EffectiveEntitlementsResponse> GetEffectiveFeaturesAsync(Guid tenantId, DateTimeOffset at, CancellationToken cancellationToken);
    Task<EffectiveFeatureResponse> SetFeaturePreferenceAsync(Guid tenantId, string featureCode, bool enabled, DateTimeOffset at, CancellationToken cancellationToken);
    Task<EffectiveQuotasResponse> GetEffectiveQuotasAsync(Guid tenantId, DateTimeOffset at, CancellationToken cancellationToken);
    Task<TenantUsageResponse> RecordUsageAsync(RecordTenantUsageSnapshot snapshot, DateTimeOffset now, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantUsageResponse>> GetUsageAsync(Guid tenantId, Guid? quotaId, DateTimeOffset? periodStart, DateTimeOffset? periodEnd, DateTimeOffset now, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> ReactivateAsync(Guid tenantId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> StartClosingAsync(Guid tenantId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<TenantLifecycleResponse> CloseAsync(Guid tenantId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
}
