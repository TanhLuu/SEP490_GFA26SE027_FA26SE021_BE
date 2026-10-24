using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface ISubscriptionRepository
{
    Task<PagedResponse<SubscriptionResponse>> GetPageAsync(Guid tenantId, int page, int pageSize, DateTimeOffset now, CancellationToken cancellationToken);
    Task<SubscriptionResponse> GetAsync(Guid tenantId, Guid subscriptionId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<SubscriptionResponse> GetCurrentAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<SubscriptionRenewalPreviewResponse> GetRenewalPreviewAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<SubscriptionChangeResponse> RenewAsync(Guid tenantId, RenewSubscriptionRequest request, DateTimeOffset now, CancellationToken cancellationToken);
    Task<SubscriptionChangeResponse> CreateNextAsync(Guid tenantId, Guid targetPlanVersionId, SubscriptionOperation operation, DateTimeOffset now, CancellationToken cancellationToken, bool activateImmediately = false);
    Task<SubscriptionResponse> ActivateNowAsync(Guid tenantId, Guid subscriptionId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<SubscriptionResponse> CancelAsync(Guid tenantId, Guid subscriptionId, string reason, DateTimeOffset now, CancellationToken cancellationToken);
    Task<int> TransitionDueAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken);
}
