

using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class AssociationRegistrationStatusRules
{
    public static AssociationRegistration CreatePendingAssignment(
        Guid submittedByAccountId,
        string? legalName,
        string? shortName,
        string? contactEmail,
        string? contactPhone,
        string? addressText,
        string? representativeName,
        string? representativeEmail,
        Guid? requestedPlanVersionId,
        DateTimeOffset createdAt)
    {
        Guard.NotEmpty(submittedByAccountId, nameof(AssociationRegistration.SubmittedByAccountId));
        ValidateOptionalPlanVersionId(requestedPlanVersionId);
        var timestamp = createdAt.ToUniversalTime();
        var registration = new AssociationRegistration
        {
            AssociationRegistrationId = Guid.NewGuid(),
            SubmittedByAccountId = submittedByAccountId,
            LegalName = ProfileValidation.Text(legalName, 255, nameof(AssociationRegistration.LegalName), required: true)!,
            ShortName = Guard.Optional(shortName, 100, nameof(AssociationRegistration.ShortName)),
            ContactEmail = ProfileValidation.Email(contactEmail, required: true)!,
            ContactPhone = ProfileValidation.Phone(contactPhone),
            AddressText = ProfileValidation.Text(addressText, 500, nameof(AssociationRegistration.AddressText)),
            RepresentativeName = ProfileValidation.Text(representativeName, 150, nameof(AssociationRegistration.RepresentativeName), required: true)!,
            RepresentativeEmail = ProfileValidation.Email(representativeEmail, required: true)!,
            RequestedPlanVersionId = requestedPlanVersionId,
            Status = AssociationRegistrationStatus.PENDING_CREATION,
            CreatedAt = timestamp,
            UpdatedAt = timestamp,
            Version = 1
        };
        registration.History.Add(AssociationRegistrationHistoryRules.New(
            registration.AssociationRegistrationId,
            null,
            AssociationRegistrationStatus.PENDING_CREATION,
            submittedByAccountId,
            timestamp));
        return registration;
    }
    // An administrative creation reserves the administrator without selecting or granting a plan.
    public static void EstablishBySuperAdmin(this AssociationRegistration associationRegistration, Guid tenantId, Guid actorId, DateTimeOffset now)
    {
        associationRegistration.EnsureStatus("establish association", AssociationRegistrationStatus.PENDING_CREATION);
        Guard.NotEmpty(tenantId, nameof(tenantId));
        Guard.NotEmpty(actorId, nameof(actorId));
        if (associationRegistration.RequestedPlanVersionId.HasValue) throw new DomainValidationException("The administrator must select the plan after association creation.");
        associationRegistration.ApprovedTenantId = tenantId;
        associationRegistration.EstablishedByAccountId = actorId;
        associationRegistration.EstablishedAt = now.ToUniversalTime();
        associationRegistration.TransitionTo(AssociationRegistrationStatus.ESTABLISHED, actorId, now);
    }
    public static void SelectInitialPlan(this AssociationRegistration associationRegistration, Guid planVersionId, Guid actorId, DateTimeOffset now)
    {
        associationRegistration.EnsureStatus("select initial plan", AssociationRegistrationStatus.ESTABLISHED);
        Guard.NotEmpty(planVersionId, nameof(planVersionId));
        if (actorId != associationRegistration.SubmittedByAccountId) throw new DomainValidationException("Only the assigned administrator may select the initial plan.");
        if (!associationRegistration.ApprovedTenantId.HasValue) throw new DomainValidationException("Association has not been established.");
        if (associationRegistration.RequestedPlanVersionId.HasValue) throw new DomainValidationException("An initial plan has already been selected.");
        associationRegistration.RequestedPlanVersionId = planVersionId;
        associationRegistration.Touch(now);
        associationRegistration.History.Add(AssociationRegistrationHistoryRules.New(associationRegistration.AssociationRegistrationId, associationRegistration.Status, associationRegistration.Status,
            actorId, now.ToUniversalTime()));
    }
    public static void ClearInitialPlan(this AssociationRegistration associationRegistration, Guid planVersionId, DateTimeOffset now)
    {
        associationRegistration.EnsureStatus("cancel initial plan", AssociationRegistrationStatus.ESTABLISHED);
        if (associationRegistration.RequestedPlanVersionId is null) return;
        if (associationRegistration.RequestedPlanVersionId != planVersionId) throw new DomainValidationException("Initial plan does not match the cancelled subscription.");
        associationRegistration.RequestedPlanVersionId = null;
        associationRegistration.Touch(now);
        associationRegistration.History.Add(AssociationRegistrationHistoryRules.New(associationRegistration.AssociationRegistrationId, associationRegistration.Status, associationRegistration.Status, null, now.ToUniversalTime()));
    }
    private static void TransitionTo(this AssociationRegistration associationRegistration, 
        AssociationRegistrationStatus toStatus,
        Guid? changedByAccountId,
        DateTimeOffset changedAt)
    {
        var fromStatus = associationRegistration.Status;
        associationRegistration.Status = toStatus;
        associationRegistration.History.Add(AssociationRegistrationHistoryRules.New(
            associationRegistration.AssociationRegistrationId,
            fromStatus,
            toStatus,
            changedByAccountId,
            changedAt));
        associationRegistration.Touch(changedAt);
    }
    private static void Touch(this AssociationRegistration associationRegistration, DateTimeOffset updatedAt)
    {
        associationRegistration.UpdatedAt = updatedAt.ToUniversalTime();
        associationRegistration.Version++;
    }
    private static void EnsureStatus(this AssociationRegistration associationRegistration, 
        string operation,
        params AssociationRegistrationStatus[] allowedStatuses)
    {
        if (!allowedStatuses.Contains(associationRegistration.Status))
        {
            throw new DomainValidationException(
                $"Cannot {operation} while registration status is {associationRegistration.Status}.");
        }
    }
    private static void ValidateOptionalPlanVersionId(Guid? requestedPlanVersionId)
    {
        if (requestedPlanVersionId.HasValue)
        {
            Guard.NotEmpty(requestedPlanVersionId.Value, nameof(AssociationRegistration.RequestedPlanVersionId));
        }
    }
}
