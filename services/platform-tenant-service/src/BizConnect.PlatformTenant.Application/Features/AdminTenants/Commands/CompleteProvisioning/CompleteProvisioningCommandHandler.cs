using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Commands.CompleteProvisioning;
public sealed class CompleteProvisioningCommandHandler(ITenantActivationStore store, IActivationSessionStore sessions, ITenantStorageProvisioner storage, TimeProvider timeProvider) : IRequestHandler<CompleteProvisioningCommand, TenantActivationResult>
{
    public async Task<TenantActivationResult> Handle(CompleteProvisioningCommand r, CancellationToken cancellationToken)
    {
        var tenantId = r.TenantId;
        // Storage first: an association is never activated before its data storage is ready.
        // A failure leaves it PROVISIONING; the integration worker and the admin action retry.
        await storage.EnsureReadyAsync(tenantId, cancellationToken);
        var completedAt = timeProvider.GetUtcNow();
        TenantActivationPersistenceResult result;
        try
        {
            result = await sessions.InTransactionAsync(async () =>
            {
                var tenant = await store.TenantAsync(tenantId, true, cancellationToken) ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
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
