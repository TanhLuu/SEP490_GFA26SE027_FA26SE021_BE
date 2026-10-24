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
    ITenantAccessAuthorizer authorizer, TimeProvider clock,
    BizConnect.PlatformTenant.Application.Integration.ISubscriptionInvoiceSynchronization? synchronization = null) : ISubscriptionTermTransitionService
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

    public Task<SubscriptionChangeResponse> CreateNextAsync(Guid tenantId, Guid targetPlanVersionId, SubscriptionOperation operation, CancellationToken ct, bool acceptRemainingTimeLoss = false)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SubscriptionManage);
        if (targetPlanVersionId == Guid.Empty) throw new ApplicationValidationException("TargetPlanVersionId is required.");
        if (operation == SubscriptionOperation.CHANGE_PLAN && !acceptRemainingTimeLoss)
            throw new ApplicationValidationException("Cần xác nhận mất thời gian còn lại của gói cũ trước khi đổi gói ngay.");
        return repository.CreateNextAsync(tenantId, targetPlanVersionId, operation, clock.GetUtcNow(), ct,
            operation == SubscriptionOperation.CHANGE_PLAN);
    }

    public Task<SubscriptionRenewalPreviewResponse> GetRenewalPreviewAsync(Guid tenantId, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SubscriptionManage);
        return repository.GetRenewalPreviewAsync(tenantId, clock.GetUtcNow(), ct);
    }

    public Task<SubscriptionChangeResponse> RenewAsync(Guid tenantId, RenewSubscriptionRequest request, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SubscriptionManage);
        if (request.ExpectedPlanVersionId == Guid.Empty || request.ExpectedSubscriptionId == Guid.Empty)
            throw new ApplicationValidationException("Vui lòng xem thông tin gia hạn trước khi xác nhận.");
        return repository.RenewAsync(tenantId, request, clock.GetUtcNow(), ct);
    }

    public Task<SubscriptionResponse> ActivateNowAsync(Guid tenantId, Guid subscriptionId, ActivateSubscriptionNowRequest request, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SubscriptionManage);
        if (!request.AcceptRemainingTimeLoss)
            throw new ApplicationValidationException("Cần xác nhận mất thời gian còn lại của gói cũ trước khi kích hoạt ngay.");
        return repository.ActivateNowAsync(tenantId, subscriptionId, clock.GetUtcNow(), ct);
    }

    public Task<SubscriptionResponse> CancelAsync(Guid tenantId, Guid subscriptionId, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SubscriptionManage);
        return repository.CancelAsync(tenantId, subscriptionId, SubscriptionCancellationReasons.RequestedByAssociation, clock.GetUtcNow(), ct);
    }

    public async Task<SubscriptionResponse> ReconcileAsync(Guid tenantId, Guid subscriptionId, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SubscriptionManage);
        if (synchronization is null) throw new ServiceUnavailableException("Subscription synchronization is unavailable.");
        await synchronization.SynchronizeAsync(tenantId, subscriptionId, null, ct);
        return await repository.GetAsync(tenantId, subscriptionId, clock.GetUtcNow(), ct);
    }

    public Task<int> TransitionDueAsync(int batchSize, CancellationToken cancellationToken)
    {
        if (batchSize is < 1 or > 500) throw new ApplicationValidationException("BatchSize must be between 1 and 500.");
        return repository.TransitionDueAsync(clock.GetUtcNow(), batchSize, cancellationToken);
    }
}
