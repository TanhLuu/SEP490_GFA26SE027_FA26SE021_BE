using MediatR;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Enums;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.Tenants.Commands.SelectInitialSubscriptionPlan;
public sealed class SelectInitialSubscriptionPlanCommandHandler(IManagedTenantStore store, ICurrentAccount actor, TimeProvider clock) : IRequestHandler<SelectInitialSubscriptionPlanCommand, Guid>
{
    public async Task<Guid> Handle(SelectInitialSubscriptionPlanCommand r, CancellationToken ct)
    {
        var registrationId = r.RegistrationId;
        var planVersionId = r.PlanVersionId;
        if (!actor.IsAuthenticated || actor.AccountId is null)
            throw new ForbiddenException("Authentication required.");
        if (planVersionId == Guid.Empty)
            throw new ApplicationValidationException("PlanVersionId is required.");
        return await store.InTransactionAsync<Guid>(null, async () =>
        {
            var registration = await store.RegistrationAsync(registrationId, false, ct);
            if (registration is null || registration.SubmittedByAccountId != actor.AccountId)
                throw new NotFoundException("Association was not found.");
            if (registration.Status != AssociationRegistrationStatus.ESTABLISHED || registration.ApprovedTenantId is not { } tenantId)
                throw new ConflictException("Association must have been created by Super Admin.");
            var tenant = await store.LockTenantAsync(tenantId, ct);
            if (tenant.Status != TenantStatus.PENDING)
                throw new ConflictException("Initial plan selection requires a pending tenant.");
            // No refunds exist, so a plan is sold only to an association whose legal dossier the platform has approved.
            if (!await store.LegalApprovedAsync(tenantId, ct))
                throw new ConflictException("The association's legal dossier must be approved before choosing a plan.", "LEGAL_VERIFICATION_REQUIRED");
            registration = await store.RegistrationAsync(registrationId, true, ct) ?? throw new InvalidOperationException("Locked registration disappeared.");
            if (registration.SubmittedByAccountId != actor.AccountId || registration.ApprovedTenantId != tenantId || registration.Status != AssociationRegistrationStatus.ESTABLISHED)
                throw new ConflictException("Association assignment changed.");
            var prior = await store.InitialTermAsync(tenantId, ct);
            if (prior is not null)
            {
                if (prior.PlanVersionId != planVersionId)
                    throw new ConflictException("An initial plan has already been selected.");
                return prior.SubscriptionId;
            }

            var now = clock.GetUtcNow();
            var version = await store.VersionAsync(planVersionId, ct) ?? throw new NotFoundException("Plan version was not found.");
            if (version.Plan.Status != CatalogStatus.ACTIVE || version.EffectiveFrom > now || version.EffectiveTo <= now)
                throw new ConflictException("Plan version is not selectable.");
            registration.SelectInitialPlan(planVersionId, actor.AccountId.Value, now);
            var subscription = TenantSubscriptionRules.CreateInitial(tenantId, planVersionId, version.BillingPeriod, now);
            store.Add(subscription);
            store.Add(SubscriptionInvoiceRequest.Create(subscription, version, now));
            await store.SaveAsync(ct);
            return subscription.SubscriptionId;
        }, ct);
    }
}
