using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Tenants;

public interface ISubscriptionTermTransitionService
{
    Task<int> TransitionDueAsync(int batchSize, CancellationToken cancellationToken);
}

public sealed class SubscriptionService(ISubscriptionRepository repository,
    ITenantAccessAuthorizer authorizer, TimeProvider clock) : ISubscriptionTermTransitionService
{
    public Task<PagedResponse<SubscriptionResponse>> GetPageAsync(Guid tenantId, int page, int pageSize, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SubscriptionRead);
        if (page < 1 || pageSize is < 1 or > 100) throw new ApplicationValidationException("Page >= 1 and pageSize between 1 and 100 are required.");
        return repository.GetPageAsync(tenantId, page, pageSize, clock.GetUtcNow(), ct);
    }

    public Task<SubscriptionResponse> GetAsync(Guid tenantId, Guid subscriptionId, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SubscriptionRead);
        return repository.GetAsync(tenantId, subscriptionId, clock.GetUtcNow(), ct);
    }

    public Task<SubscriptionResponse> GetCurrentAsync(Guid tenantId, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SubscriptionRead);
        return repository.GetCurrentAsync(tenantId, clock.GetUtcNow(), ct);
    }

    public Task<SubscriptionChangeResponse> CreateNextAsync(Guid tenantId, Guid targetPlanVersionId, SubscriptionOperation operation, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SubscriptionManage);
        if (targetPlanVersionId == Guid.Empty) throw new ApplicationValidationException("TargetPlanVersionId is required.");
        return repository.CreateNextAsync(tenantId, targetPlanVersionId, operation, clock.GetUtcNow(), ct);
    }

    public Task<SubscriptionResponse> CancelAsync(Guid tenantId, Guid subscriptionId, CancelSubscriptionRequest request, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SubscriptionManage);
        if (request.EffectiveMode != "END_OF_TERM" || string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 2000)
            throw new ApplicationValidationException("Reason (max 2000) and effectiveMode END_OF_TERM are required.");
        return repository.CancelAsync(tenantId, subscriptionId, request.Reason, clock.GetUtcNow(), ct);
    }

    public Task<int> TransitionDueAsync(int batchSize, CancellationToken cancellationToken)
    {
        if (batchSize is < 1 or > 500) throw new ApplicationValidationException("BatchSize must be between 1 and 500.");
        return repository.TransitionDueAsync(clock.GetUtcNow(), batchSize, cancellationToken);
    }
}
