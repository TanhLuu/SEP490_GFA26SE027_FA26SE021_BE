using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments;
// Shared registration-owner checks; public handlers own each mutation's input checks.
public abstract class InitialPaymentContext(IInitialPaymentStore store, ICurrentAccount actor, ISubscriptionBillingClient billing, ISubscriptionInvoiceSynchronization? synchronization)
{
    protected async Task<JsonElement> SendAsync(Guid registrationId, Guid? requestId, CancellationToken ct, string? returnOrigin = null, Guid? intentId = null, string? returnPath = null)
    {
        if (!actor.IsAuthenticated || actor.AccountId is null)
            throw new ForbiddenException("Authentication is required.");
        var registration = await store.RegistrationAsync(registrationId, actor.AccountId.Value, ct) ?? throw new NotFoundException("Registration was not found.");
        if (registration.Status != AssociationRegistrationStatus.ESTABLISHED || registration.ApprovedTenantId is not { } tenant)
            throw new ConflictException("Initial payment requires an association created by Super Admin.");
        var subscription = await store.InitialAsync(tenant, null, ct) ?? throw new ConflictException("Select an initial subscription plan before payment.");
        var state = await store.StatusAsync(tenant, ct);
        if (requestId is not null && (subscription.Status != TenantSubscriptionStatus.PENDING_PAYMENT || state is not (TenantStatus.PENDING or TenantStatus.PROVISIONING)))
            throw new ConflictException("Initial payment is no longer available.");
        var result = requestId is { } clientRequest
            ? await billing.CreatePaymentAsync(tenant, subscription.SubscriptionId,
                new(clientRequest, returnOrigin, returnPath, registrationId), ct)
            : intentId is { } intent
                ? await billing.RefreshPaymentAsync(tenant, subscription.SubscriptionId, intent, ct)
                : await billing.GetInvoiceAsync(tenant, subscription.SubscriptionId, ct);
        if (intentId is not null && synchronization is not null)
            await synchronization.SynchronizeAsync(tenant, subscription.SubscriptionId, null, ct);
        return result;
    }
}
