using System.Net.Mail;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed class AdminTenantSetup(PlatformTenantDbContext db, ICurrentAccount actor,
    PlatformMachineClient iam, IHttpClientFactory httpClients, TimeProvider clock) : IAdminTenantSetup
{
    public async Task<ManagedTenantCreated> CreateAsync(CreateManagedTenantRequest request, CancellationToken ct)
    {
        if (!actor.IsAuthenticated || !actor.IsSuperAdmin || actor.AccountId is not { } actorId)
            throw new ForbiddenException("Only Super Admin may create an association.");
        if (request.ClientRequestId == Guid.Empty) throw new ApplicationValidationException("ClientRequestId is required.");
        ValidateEmail(request.ContactEmail); ValidateEmail(request.AdministratorEmail);
        // Validate domain data before provisioning IAM. Request identity also fences retries across the two services.
        var tenantId = request.ClientRequestId;
        var candidate = AssociationRegistration.CreatePendingAssignment(Guid.NewGuid(), request.LegalName, request.ShortName,
            request.ContactEmail, request.ContactPhone, request.AddressText, request.AdministratorName,
            request.AdministratorEmail.Trim().ToLowerInvariant(), null, clock.GetUtcNow());
        var existing = await db.AssociationRegistrations.AsNoTracking().SingleOrDefaultAsync(r => r.ApprovedTenantId == tenantId, ct);
        if (existing is not null)
        {
            if (existing.LegalName != candidate.LegalName || existing.RepresentativeEmail != candidate.RepresentativeEmail
                || existing.ContactEmail != candidate.ContactEmail || existing.ShortName != candidate.ShortName
                || existing.ContactPhone != candidate.ContactPhone || existing.AddressText != candidate.AddressText
                || existing.RepresentativeName != candidate.RepresentativeName || existing.EstablishedByAccountId != actorId)
                throw new ConflictException("ClientRequestId was already used with different association details.");
        }
        using var provisioningHttp = httpClients.CreateClient("IamAdministratorProvisioning");
        var account = await iam.ProvisionAdministratorAsync(request.ClientRequestId, tenantId, actorId,
            candidate.RepresentativeEmail, candidate.RepresentativeName, provisioningHttp, ct);
        if (existing is not null) return new(tenantId, existing.AssociationRegistrationId, account.AccountId, account.EmailAccepted);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Serialize initial creation and duplicate requests in the owned database; no transaction spans IAM HTTP.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({tenantId.ToString()}, 0))", ct);
        existing = await db.AssociationRegistrations.AsNoTracking().SingleOrDefaultAsync(r => r.ApprovedTenantId == tenantId, ct);
        if (existing is not null) return new(tenantId, existing.AssociationRegistrationId, account.AccountId, account.EmailAccepted);
        var now = clock.GetUtcNow();
        var registration = AssociationRegistration.CreatePendingAssignment(account.AccountId, candidate.LegalName, candidate.ShortName,
            candidate.ContactEmail, candidate.ContactPhone, candidate.AddressText, candidate.RepresentativeName,
            candidate.RepresentativeEmail, null, now);
        registration.EstablishBySuperAdmin(tenantId, actorId, now);
        db.AssociationRegistrations.Add(registration);
        db.Tenants.Add(Tenant.CreatePending(tenantId, "TEN-" + tenantId.ToString("N"), candidate.LegalName, actorId, now));
        db.TenantProfiles.Add(TenantProfile.CreateInitial(tenantId, candidate.LegalName, candidate.ShortName,
            candidate.ContactEmail, candidate.ContactPhone, candidate.AddressText, now));
        db.OutboxMessages.Add(AssociationAdminAccessRequest.Create(IntegrationEventTypes.AssociationAdminAccessPreparationRequested,
            account.AccountId, tenantId, now));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(tenantId, registration.AssociationRegistrationId, account.AccountId, account.EmailAccepted);
    }

    public async Task<Guid> SelectPlanAsync(Guid registrationId, Guid planVersionId, CancellationToken ct)
    {
        if (!actor.IsAuthenticated || actor.AccountId is null) throw new ForbiddenException("Authentication required.");
        if (planVersionId == Guid.Empty) throw new ApplicationValidationException("PlanVersionId is required.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var registration = await db.AssociationRegistrations.AsNoTracking().SingleOrDefaultAsync(r => r.AssociationRegistrationId == registrationId, ct);
        if (registration is null || registration.SubmittedByAccountId != actor.AccountId) throw new NotFoundException("Association was not found.");
        if (registration.Status != AssociationRegistrationStatus.ESTABLISHED || registration.ApprovedTenantId is not { } tenantId)
            throw new ConflictException("Association must have been created by Super Admin.");
        var tenant = await db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {tenantId} FOR UPDATE").SingleAsync(ct);
        if (tenant.Status != TenantStatus.PENDING) throw new ConflictException("Initial plan selection requires a pending tenant.");
        // No refunds exist, so a plan is sold only to an association whose legal dossier the platform has approved.
        if (!await AssociationLegalRules.ApprovedAsync(db, tenantId, ct))
            throw new ConflictException("The association's legal dossier must be approved before choosing a plan.", "LEGAL_VERIFICATION_REQUIRED");
        registration = await db.AssociationRegistrations.FromSqlInterpolated(
            $"SELECT * FROM association_registrations WHERE association_registration_id = {registrationId} FOR UPDATE").SingleAsync(ct);
        if (registration.SubmittedByAccountId != actor.AccountId || registration.ApprovedTenantId != tenantId || registration.Status != AssociationRegistrationStatus.ESTABLISHED)
            throw new ConflictException("Association assignment changed.");
        var prior = await db.TenantSubscriptions.SingleOrDefaultAsync(s => s.TenantId == tenantId && s.Operation == SubscriptionOperation.INITIAL && s.Status != TenantSubscriptionStatus.CANCELLED, ct);
        if (prior is not null)
        {
            if (prior.PlanVersionId != planVersionId) throw new ConflictException("An initial plan has already been selected.");
            return prior.SubscriptionId;
        }
        var now = clock.GetUtcNow();
        var version = await db.PlanVersions.Include(v => v.Plan).SingleOrDefaultAsync(v => v.PlanVersionId == planVersionId, ct)
            ?? throw new NotFoundException("Plan version was not found.");
        if (version.Plan.Status != CatalogStatus.ACTIVE || version.EffectiveFrom > now || version.EffectiveTo <= now)
            throw new ConflictException("Plan version is not selectable.");
        registration.SelectInitialPlan(planVersionId, actor.AccountId.Value, now);
        var subscription = TenantSubscription.CreateInitial(tenantId, planVersionId, version.BillingPeriod, now);
        db.TenantSubscriptions.Add(subscription);
        db.OutboxMessages.Add(SubscriptionInvoiceRequest.Create(subscription, version, now));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return subscription.SubscriptionId;
    }
    private static void ValidateEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 320 || email.Any(char.IsControl)
            || !MailAddress.TryCreate(email.Trim(), out var parsed) || parsed.Address != email.Trim())
            throw new ApplicationValidationException("A valid email is required.");
    }
}
