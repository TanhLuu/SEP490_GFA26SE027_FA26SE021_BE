using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;
using BizConnect.PlatformTenant.Application.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments;
// Shared registration-owner read and outbound transport; public handlers own each mutation's input checks.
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
        var path = $"api/internal/billing/platform-subscription-invoices/by-source/{subscription.SubscriptionId:D}";
        if (requestId is not null)
            path += "/payment-intents";
        if (intentId is not null)
            path += $"/payment-intents/{intentId:D}/refresh";
        path += $"?tenantId={tenant:D}";
        try
        {
            var result = await billing.SendAsync(requestId is null && intentId is null ? HttpMethod.Get : HttpMethod.Post, path, tenant, requestId is null && intentId is null ? "billing.platform-subscription.read" : "billing.platform-subscription.read billing.platform-subscription.pay", requestId is null ? null : new { ClientRequestId = requestId, ReturnOrigin = returnOrigin, ReturnPath = returnPath, RegistrationId = registrationId }, ct);
            if (intentId is not null && synchronization is not null)
                await synchronization.SynchronizeAsync(tenant, subscription.SubscriptionId, null, ct);
            return result;
        }
        catch (HttpRequestException)
        {
            throw new ServiceUnavailableException("Initial billing is temporarily unavailable.");
        }
    }
}
