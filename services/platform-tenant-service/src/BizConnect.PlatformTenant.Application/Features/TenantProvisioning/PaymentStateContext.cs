using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
public abstract class PaymentStateContext(ITenantActivationStore store)
{
    protected readonly ITenantActivationStore store = store;
    protected const int PayloadVersion = 1;
    protected async Task<(Tenant Tenant, TenantSubscription Subscription)> LoadPaymentStateWithLockAsync(Guid tenantId, Guid subscriptionId, CancellationToken cancellationToken)
    {
        var tenant = await store.TenantAsync(tenantId, true, cancellationToken) ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var subscription = tenant.Subscriptions.SingleOrDefault(item => item.SubscriptionId == subscriptionId);
        if (subscription is null)
        {
            var ownerTenantId = await store.SubscriptionOwnerAsync(subscriptionId, cancellationToken);
            if (ownerTenantId.HasValue)
            {
                throw new ConflictException("Subscription does not belong to the supplied Tenant.");
            }

            throw new NotFoundException($"Subscription '{subscriptionId}' was not found.");
        }

        if (subscription.PlanVersion is null)
        {
            throw new NotFoundException($"PlanVersion '{subscription.PlanVersionId}' was not found.");
        }

        return (tenant, subscription);
    }

    protected async Task<(Tenant Tenant, TenantSubscription Subscription)> LoadPaymentStateAsync(Guid tenantId, Guid subscriptionId, CancellationToken cancellationToken)
    {
        var tenant = await store.TenantAsync(tenantId, false, cancellationToken) ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var subscription = tenant.Subscriptions.SingleOrDefault(item => item.SubscriptionId == subscriptionId) ?? throw new NotFoundException($"Subscription '{subscriptionId}' was not found.");
        return (tenant, subscription);
    }

    protected static void EnsureSameInboxPayload(InboxMessage inbox, string serializedPayload, PlatformSubscriptionPaymentVerified payment)
    {
        if (inbox.EventType != payment.SourceEventType || inbox.ProducerService != payment.SourceProducer || inbox.PayloadVersion != PayloadVersion || !System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(inbox.Payload), System.Text.Json.Nodes.JsonNode.Parse(serializedPayload)))
        {
            throw new ConflictException($"EventId '{inbox.EventId}' was already used with a different payload.");
        }
    }
}
