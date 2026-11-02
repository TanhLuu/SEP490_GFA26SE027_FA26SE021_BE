using System.Net.Mail;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Commands.CreateManagedTenant;
public sealed class CreateManagedTenantCommandHandler(IManagedTenantStore store, IAdministratorProvisioning provisioning, ICurrentAccount actor, TimeProvider clock) : IRequestHandler<CreateManagedTenantCommand, ManagedTenantCreated>
{
    public async Task<ManagedTenantCreated> Handle(CreateManagedTenantCommand r, CancellationToken ct)
    {
        var request = r.Request;
        if (!actor.IsAuthenticated || !actor.IsSuperAdmin || actor.AccountId is not { } actorId)
            throw new ForbiddenException("Only Super Admin may create an association.");
        if (request.ClientRequestId == Guid.Empty)
            throw new ApplicationValidationException("ClientRequestId is required.");
        ValidateEmail(request.ContactEmail);
        ValidateEmail(request.AdministratorEmail);
        // Validate domain data before provisioning IAM. Request identity also fences retries across the two services.
        var tenantId = request.ClientRequestId;
        var candidate = AssociationRegistration.CreatePendingAssignment(Guid.NewGuid(), request.LegalName, request.ShortName, request.ContactEmail, request.ContactPhone, request.AddressText, request.AdministratorName, request.AdministratorEmail.Trim().ToLowerInvariant(), null, clock.GetUtcNow());
        var existing = await store.RegistrationByTenantAsync(tenantId, ct);
        if (existing is not null)
        {
            if (existing.LegalName != candidate.LegalName || existing.RepresentativeEmail != candidate.RepresentativeEmail || existing.ContactEmail != candidate.ContactEmail || existing.ShortName != candidate.ShortName || existing.ContactPhone != candidate.ContactPhone || existing.AddressText != candidate.AddressText || existing.RepresentativeName != candidate.RepresentativeName || existing.EstablishedByAccountId != actorId)
                throw new ConflictException("ClientRequestId was already used with different association details.");
        }

        var account = await provisioning.ProvisionAsync(request.ClientRequestId, tenantId, actorId, candidate.RepresentativeEmail, candidate.RepresentativeName, ct);
        if (existing is not null)
            return new(tenantId, existing.AssociationRegistrationId, account.AccountId, account.EmailAccepted);
        return await store.InTransactionAsync<ManagedTenantCreated>(tenantId, async () =>
        {
            existing = await store.RegistrationByTenantAsync(tenantId, ct);
            if (existing is not null)
                return new(tenantId, existing.AssociationRegistrationId, account.AccountId, account.EmailAccepted);
            var now = clock.GetUtcNow();
            var registration = AssociationRegistration.CreatePendingAssignment(account.AccountId, candidate.LegalName, candidate.ShortName, candidate.ContactEmail, candidate.ContactPhone, candidate.AddressText, candidate.RepresentativeName, candidate.RepresentativeEmail, null, now);
            registration.EstablishBySuperAdmin(tenantId, actorId, now);
            store.Add(registration);
            store.Add(Tenant.CreatePending(tenantId, "TEN-" + tenantId.ToString("N"), candidate.LegalName, actorId, now));
            store.Add(TenantProfile.CreateInitial(tenantId, candidate.LegalName, candidate.ShortName, candidate.ContactEmail, candidate.ContactPhone, candidate.AddressText, now));
            store.Add(AssociationAdminAccessRequest.Create(IntegrationEventTypes.AssociationAdminAccessPreparationRequested, account.AccountId, tenantId, now));
            await store.SaveAsync(ct);
            return new(tenantId, registration.AssociationRegistrationId, account.AccountId, account.EmailAccepted);
        }, ct);
    }

    private static void ValidateEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 320 || email.Any(char.IsControl) || !MailAddress.TryCreate(email.Trim(), out var parsed) || parsed.Address != email.Trim())
            throw new ApplicationValidationException("A valid email is required.");
    }
}
