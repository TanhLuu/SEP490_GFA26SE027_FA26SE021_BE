using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public sealed record VerifiedPaymentPersistenceResult(
    Tenant Tenant,
    TenantSubscription Subscription,
    bool WasDuplicateEvent,
    bool WasAlreadyHandled);

public sealed record TenantActivationPersistenceResult(
    Tenant Tenant,
    TenantSubscription Subscription,
    bool WasAlreadyActive);

public interface ITenantActivationRepository
{
    Task<VerifiedPaymentPersistenceResult> ProcessVerifiedPaymentAsync(
        PlatformSubscriptionPaymentVerified payment,
        string serializedPayload,
        DateTimeOffset receivedAt,
        CancellationToken cancellationToken);

    Task<TenantActivationPersistenceResult> CompleteProvisioningAsync(
        Guid tenantId,
        DateTimeOffset completedAt,
        CancellationToken cancellationToken);
}
