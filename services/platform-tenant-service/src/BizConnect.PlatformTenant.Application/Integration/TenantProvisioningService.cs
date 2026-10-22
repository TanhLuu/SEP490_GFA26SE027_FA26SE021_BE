using BizConnect.PlatformTenant.Application.Abstractions;

namespace BizConnect.PlatformTenant.Application.Integration;

public sealed class TenantProvisioningService(
    ITenantActivationRepository repository,
    ITenantStorageProvisioner storage,
    TimeProvider timeProvider) : ITenantProvisioningService
{
    public async Task<TenantActivationResult> CompleteAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        // Storage first: an association is never activated before its data storage is ready.
        // A failure leaves it PROVISIONING; the integration worker and the admin action retry.
        await storage.EnsureReadyAsync(tenantId, cancellationToken);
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
