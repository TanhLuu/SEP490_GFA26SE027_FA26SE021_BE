using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed class TenantOperationsService(
    ITenantOperationsRepository repository,
    ITenantAccessAuthorizer accessAuthorizer,
    ICurrentAccount currentAccount,
    TimeProvider timeProvider) : ITenantOperationsService, ITenantUsageRecorder
{
    public Task<EffectiveEntitlementsResponse> GetEffectiveFeaturesAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.FeatureRead);
        return repository.GetEffectiveFeaturesAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<EffectiveEntitlementsResponse> GetFeatureSettingsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.FeatureConfigure);
        return repository.GetEffectiveFeaturesAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<EffectiveFeatureResponse> SetFeaturePreferenceAsync(Guid tenantId, string featureCode,
        UpdateTenantFeaturePreferenceRequest request, CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.FeatureConfigure);
        return repository.SetFeaturePreferenceAsync(tenantId, featureCode, request.Enabled, timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<EffectiveQuotasResponse> GetEffectiveQuotasAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.QuotaRead);
        return repository.GetEffectiveQuotasAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<IReadOnlyList<TenantUsageResponse>> GetUsageAsync(Guid tenantId, Guid? quotaId, DateTimeOffset? periodStart, DateTimeOffset? periodEnd, CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.UsageRead);
        if (periodStart.HasValue && periodEnd.HasValue && periodEnd <= periodStart)
        {
            throw new ApplicationValidationException("periodEnd must be later than periodStart.");
        }

        return repository.GetUsageAsync(tenantId, quotaId, periodStart, periodEnd, timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<TenantLifecycleResponse> ChangeSuspensionAsync(Guid tenantId, bool suspend, TenantSuspensionRequest request, CancellationToken ct) =>
        repository.ChangeSuspensionAsync(tenantId, GetAccountId(), suspend, request, timeProvider.GetUtcNow(), ct);

    public Task<TenantLifecycleResponse> ReactivateAsync(Guid tenantId, CancellationToken cancellationToken) =>
        repository.ReactivateAsync(tenantId, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);

    public Task<TenantLifecycleResponse> StartClosingAsync(Guid tenantId, CancellationToken cancellationToken) =>
        repository.StartClosingAsync(tenantId, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);

    public Task<TenantLifecycleResponse> CloseAsync(Guid tenantId, CancellationToken cancellationToken) =>
        repository.CloseAsync(tenantId, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);

    public Task<TenantUsageResponse> RecordAsync(RecordTenantUsageSnapshot snapshot, CancellationToken cancellationToken) =>
        repository.RecordUsageAsync(snapshot, timeProvider.GetUtcNow(), cancellationToken);

    private Guid GetAccountId() => currentAccount.AccountId
        ?? throw new ForbiddenException("The authenticated principal has no valid account ID.");
}
