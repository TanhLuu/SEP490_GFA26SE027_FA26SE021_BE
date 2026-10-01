using BizConnect.PlatformTenant.Application.Abstractions;

namespace BizConnect.PlatformTenant.Application.Integration;

public sealed class TenantProvisioningService(
    ITenantActivationRepository repository,
    TimeProvider timeProvider) : ITenantProvisioningService
{
    public async Task<TenantActivationResult> CompleteAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var result = await repository.CompleteProvisioningAsync(
            tenantId,
            timeProvider.GetUtcNow(),
            cancellationToken);
        return new TenantActivationResult(
            result.Tenant.TenantId,
            result.Subscription.SubscriptionId,
            result.Tenant.Status.ToString(),
            result.Subscription.Status.ToString(),
            result.Subscription.StartsAt,
            result.Subscription.EndsAt,
            result.Tenant.ProvisionedAt,
            result.Tenant.ActivatedAt,
            result.WasAlreadyActive);
    }
}
