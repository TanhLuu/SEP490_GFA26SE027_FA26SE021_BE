using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed class TenantOperationsService(
    ITenantOperationsRepository repository,
    ITenantAccessAuthorizer accessAuthorizer,
    ICurrentAccount currentAccount,
    TimeProvider timeProvider) : ITenantOperationsService, ITenantUsageRecorder, ITenantExportProcessor
{
    public Task<TenantFeatureOverrideResponse> CreateFeatureOverrideAsync(Guid tenantId, CreateFeatureOverrideRequest request, CancellationToken cancellationToken) =>
        repository.CreateFeatureOverrideAsync(tenantId, request, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);

    public Task<IReadOnlyList<TenantFeatureOverrideResponse>> GetFeatureOverridesAsync(Guid tenantId, CancellationToken cancellationToken) =>
        repository.GetFeatureOverridesAsync(tenantId, cancellationToken);

    public Task<TenantFeatureOverrideResponse> ExpireFeatureOverrideAsync(Guid tenantId, Guid overrideId, CancellationToken cancellationToken) =>
        repository.ExpireFeatureOverrideAsync(tenantId, overrideId, timeProvider.GetUtcNow(), cancellationToken);

    public Task<TenantQuotaOverrideResponse> CreateQuotaOverrideAsync(Guid tenantId, CreateQuotaOverrideRequest request, CancellationToken cancellationToken) =>
        repository.CreateQuotaOverrideAsync(tenantId, request, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);

    public Task<IReadOnlyList<TenantQuotaOverrideResponse>> GetQuotaOverridesAsync(Guid tenantId, CancellationToken cancellationToken) =>
        repository.GetQuotaOverridesAsync(tenantId, cancellationToken);

    public Task<TenantQuotaOverrideResponse> ExpireQuotaOverrideAsync(Guid tenantId, Guid overrideId, CancellationToken cancellationToken) =>
        repository.ExpireQuotaOverrideAsync(tenantId, overrideId, timeProvider.GetUtcNow(), cancellationToken);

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

    public Task<TenantLifecycleResponse> SuspendAsync(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken) =>
        repository.SuspendAsync(tenantId, request.Reason, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);

    public Task<TenantLifecycleResponse> ReactivateAsync(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken) =>
        repository.ReactivateAsync(tenantId, request.Reason, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);

    public Task<TenantLifecycleResponse> StartClosingAsync(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken) =>
        repository.StartClosingAsync(tenantId, request.Reason, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);

    public Task<TenantLifecycleResponse> CloseAsync(Guid tenantId, TenantLifecycleRequest request, CancellationToken cancellationToken) =>
        repository.CloseAsync(tenantId, request.Reason, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);

    public Task<TenantExportPackageResponse> RequestExportAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.ExportRequest);
        return repository.RequestExportAsync(tenantId, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<IReadOnlyList<TenantExportPackageResponse>> GetExportsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.ExportRead);
        return repository.GetExportsAsync(tenantId, cancellationToken);
    }

    public async Task<TenantExportPackageResponse> GetExportAsync(Guid tenantId, Guid exportPackageId, CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.ExportRead);
        return await repository.GetExportAsync(tenantId, exportPackageId, cancellationToken)
            ?? throw new NotFoundException($"TenantExportPackage '{exportPackageId}' was not found.");
    }

    public Task<TenantUsageResponse> RecordAsync(RecordTenantUsageSnapshot snapshot, CancellationToken cancellationToken) =>
        repository.RecordUsageAsync(snapshot, timeProvider.GetUtcNow(), cancellationToken);

    Task<TenantExportPackageResponse> ITenantExportProcessor.StartAsync(Guid exportPackageId, CancellationToken cancellationToken) =>
        repository.StartExportGenerationAsync(exportPackageId, cancellationToken);

    Task<TenantExportPackageResponse> ITenantExportProcessor.CompleteAsync(Guid exportPackageId, CompleteTenantExportPackage completion, CancellationToken cancellationToken) =>
        repository.CompleteExportAsync(exportPackageId, completion, cancellationToken);

    Task<TenantExportPackageResponse> ITenantExportProcessor.FailAsync(Guid exportPackageId, CancellationToken cancellationToken) =>
        repository.FailExportAsync(exportPackageId, cancellationToken);

    Task<TenantExportPackageResponse> ITenantExportProcessor.MarkDownloadedAsync(Guid exportPackageId, CancellationToken cancellationToken) =>
        repository.MarkExportDownloadedAsync(exportPackageId, cancellationToken);

    Task<TenantExportPackageResponse> ITenantExportProcessor.ExpireAsync(Guid exportPackageId, CancellationToken cancellationToken) =>
        repository.ExpireExportAsync(exportPackageId, timeProvider.GetUtcNow(), cancellationToken);

    private Guid GetAccountId() => currentAccount.AccountId
        ?? throw new ForbiddenException("The authenticated principal has no valid account ID.");
}
