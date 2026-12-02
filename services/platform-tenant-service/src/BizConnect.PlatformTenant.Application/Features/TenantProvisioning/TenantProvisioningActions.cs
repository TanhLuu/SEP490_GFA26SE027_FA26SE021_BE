using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantStorage;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
public sealed class TenantProvisioningActions(ITenantActivationStore store, IActivationSessionStore sessions, ITenantStorageProvisioner storage, TimeProvider timeProvider) : PaymentStateContext(store)
{
    public async Task RecordFailedPaymentAsync(PlatformSubscriptionPaymentVerified payment, string payload, DateTimeOffset receivedAt, string error, CancellationToken ct)
    {
        var serializedPayload = payload;
        store.Clear();
        var inbox = await store.InboxAsync(payment.EventId, true, CancellationToken.None);
        if (inbox?.Status == InboxMessageStatus.PROCESSED)
        {
            return;
        }

        if (inbox is null)
        {
            inbox = InboxMessageRules.Receive(payment.EventId, payment.SourceEventType, payment.SourceProducer, payment.SourceAggregateId is null ? "TenantSubscription" : "Invoice", payment.SourceAggregateId ?? payment.SubscriptionId, PayloadVersion, serializedPayload, payment.OccurredAt, receivedAt);
            store.Add(inbox);
        }
        else
        {
            EnsureSameInboxPayload(inbox, serializedPayload, payment);
        }

        inbox.MarkFailed(error.Length <= 2000 ? error : error[..2000]);
        await store.SaveAsync(CancellationToken.None);
    }

    public async Task<TenantActivationResult> CompleteTenantProvisioningAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var candidate = await store.TenantAsync(tenantId, false, cancellationToken)
            ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        if (candidate.Status is not (TenantStatus.PROVISIONING or TenantStatus.ACTIVE))
            throw new ConflictException($"Provisioning cannot be completed while Tenant status is {candidate.Status}.");
        TenantStorageRules.EnsureCanProvision(candidate);
        // Verify payment before any schema creation; verify current state again under lock before activation.
        // A storage failure leaves it PROVISIONING so the worker and admin can retry.
        await storage.EnsureReadyAsync(tenantId, cancellationToken);
        var completedAt = timeProvider.GetUtcNow();
        TenantActivationPersistenceResult result;
        try
        {
            result = await sessions.InTransactionAsync(async () =>
            {
                var tenant = await store.TenantAsync(tenantId, true, cancellationToken) ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
                TenantStorageRules.EnsureCanProvision(tenant);
                var subscription = tenant.Subscriptions.SingleOrDefault(item => item.Operation == SubscriptionOperation.INITIAL && item.Status != TenantSubscriptionStatus.CANCELLED) ?? throw new ConflictException("Tenant has no subscription to activate.");
                if (tenant.Status == TenantStatus.ACTIVE)
                {
                    if (tenant.ActivatedAt is null)
                    {
                        throw new ConflictException("Tenant activation state is inconsistent with its subscription.");
                    }

                    return new TenantActivationPersistenceResult(tenant, subscription, WasAlreadyActive: true);
                }

                if (tenant.Status != TenantStatus.PROVISIONING)
                {
                    throw new ConflictException($"Provisioning cannot be completed while Tenant status is {tenant.Status}.");
                }

                if (tenant.Profile is null)
                {
                    throw new ConflictException("TenantProfile is required before activation.");
                }

                if (!await store.LegalApprovedAsync(tenantId, cancellationToken))
                {
                    throw new ConflictException("The association's legal dossier must be approved before activation.", "LEGAL_VERIFICATION_REQUIRED");
                }

                if (subscription.Status != TenantSubscriptionStatus.PENDING_PAYMENT || !subscription.BillingInvoiceId.HasValue)
                {
                    throw new ConflictException("A verified pending subscription is required before activation.");
                }

                var preparationCompleted = await store.PreparationCompletedAsync(tenantId, cancellationToken);
                if (!preparationCompleted)
                {
                    throw new ConflictException("Association administrator access preparation has not completed.");
                }

                subscription.Activate(completedAt, subscription.PlanVersion.BillingPeriod);
                tenant.Activate(completedAt);
                var administratorAccountId = await store.AdministratorAsync(tenantId, cancellationToken) ?? throw new ConflictException("The approved registration and administrator candidate could not be resolved.");
                store.Add(AssociationAdminAccessRequest.Create(IntegrationEventTypes.AssociationAdminAccessActivationRequested, administratorAccountId, tenantId, completedAt, tenant.Version));
                await store.SaveAsync(cancellationToken);
                return new TenantActivationPersistenceResult(tenant, subscription, WasAlreadyActive: false);
            }, cancellationToken, exception => throw new ConflictException("Tenant activation changed concurrently.", exception), exception => throw new ConflictException("Tenant activation conflicts with current data.", exception));
        }
        catch (DomainValidationException exception)
        {
            throw new ConflictException(exception.Message, exception);
        }

        return new(result.Tenant.TenantId, result.Subscription.SubscriptionId, result.Tenant.Status.ToString(), result.Subscription.Status.ToString(), result.Subscription.StartsAt, result.Subscription.EndsAt, result.Tenant.ProvisionedAt, result.Tenant.ActivatedAt, result.WasAlreadyActive);
    }
}
