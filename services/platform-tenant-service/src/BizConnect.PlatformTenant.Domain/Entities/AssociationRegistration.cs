using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class AssociationRegistration
{
    private readonly List<AssociationRegistrationDocument> _documents = [];
    private readonly List<AssociationRegistrationInformationRequest> _informationRequests = [];
    private readonly List<AssociationRegistrationHistory> _history = [];

    private AssociationRegistration()
    {
    }

    public Guid AssociationRegistrationId { get; private set; }

    public Guid SubmittedByAccountId { get; private set; }

    public string LegalName { get; private set; } = string.Empty;

    public string? ShortName { get; private set; }

    public string ContactEmail { get; private set; } = string.Empty;

    public string? ContactPhone { get; private set; }

    public string? AddressText { get; private set; }

    public string RepresentativeName { get; private set; } = string.Empty;

    public string RepresentativeEmail { get; private set; } = string.Empty;

    public Guid? RequestedPlanVersionId { get; private set; }

    public AssociationRegistrationStatus Status { get; private set; }

    public Guid? ApprovedTenantId { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public Guid? ReviewedByAccountId { get; private set; }

    public string? RejectionReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public long Version { get; private set; }

    public PlanVersion? RequestedPlanVersion { get; private set; }

    // Historical evidence remains mapped/readable; the retired review workflow has no mutation methods.
    public IReadOnlyCollection<AssociationRegistrationDocument> Documents => _documents;

    public IReadOnlyCollection<AssociationRegistrationInformationRequest> InformationRequests =>
        _informationRequests;

    public IReadOnlyCollection<AssociationRegistrationHistory> History => _history;

    public static AssociationRegistration CreateDraft(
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
        Guard.NotEmpty(submittedByAccountId, nameof(SubmittedByAccountId));
        ValidateOptionalPlanVersionId(requestedPlanVersionId);
        var timestamp = createdAt.ToUniversalTime();
        var registration = new AssociationRegistration
        {
            AssociationRegistrationId = Guid.NewGuid(),
            SubmittedByAccountId = submittedByAccountId,
            LegalName = Guard.Required(legalName, 255, nameof(LegalName)),
            ShortName = Guard.Optional(shortName, 100, nameof(ShortName)),
            ContactEmail = Guard.Required(contactEmail, 320, nameof(ContactEmail)),
            ContactPhone = Guard.Optional(contactPhone, 30, nameof(ContactPhone)),
            AddressText = Guard.Optional(addressText),
            RepresentativeName = Guard.Required(
                representativeName,
                150,
                nameof(RepresentativeName)),
            RepresentativeEmail = Guard.Required(
                representativeEmail,
                320,
                nameof(RepresentativeEmail)),
            RequestedPlanVersionId = requestedPlanVersionId,
            Status = AssociationRegistrationStatus.DRAFT,
            CreatedAt = timestamp,
            UpdatedAt = timestamp,
            Version = 1
        };
        registration._history.Add(new AssociationRegistrationHistory(
            registration.AssociationRegistrationId,
            null,
            AssociationRegistrationStatus.DRAFT,
            "Registration draft created.",
            submittedByAccountId,
            timestamp));
        return registration;
    }

    // An administrative creation reserves the administrator without selecting or granting a plan.
    public void EstablishBySuperAdmin(Guid tenantId, Guid actorId, DateTimeOffset now)
    {
        EnsureStatus("establish association", AssociationRegistrationStatus.DRAFT);
        Guard.NotEmpty(tenantId, nameof(tenantId));
        Guard.NotEmpty(actorId, nameof(actorId));
        if (RequestedPlanVersionId.HasValue) throw new DomainValidationException("The administrator must select the plan after association creation.");
        ApprovedTenantId = tenantId;
        ReviewedByAccountId = actorId;
        ReviewedAt = now.ToUniversalTime();
        TransitionTo(AssociationRegistrationStatus.APPROVED, "Association created by Super Admin; awaiting plan selection.", actorId, now);
    }

    public void SelectInitialPlan(Guid planVersionId, Guid actorId, DateTimeOffset now)
    {
        EnsureStatus("select initial plan", AssociationRegistrationStatus.APPROVED);
        Guard.NotEmpty(planVersionId, nameof(planVersionId));
        if (actorId != SubmittedByAccountId) throw new DomainValidationException("Only the assigned administrator may select the initial plan.");
        if (!ApprovedTenantId.HasValue) throw new DomainValidationException("Association has not been established.");
        if (RequestedPlanVersionId.HasValue) throw new DomainValidationException("An initial plan has already been selected.");
        RequestedPlanVersionId = planVersionId;
        Touch(now);
        _history.Add(new AssociationRegistrationHistory(AssociationRegistrationId, Status, Status,
            "Administrator selected initial subscription plan.", actorId, now.ToUniversalTime()));
    }

    private void TransitionTo(
        AssociationRegistrationStatus toStatus,
        string? reason,
        Guid? changedByAccountId,
        DateTimeOffset changedAt)
    {
        var fromStatus = Status;
        Status = toStatus;
        _history.Add(new AssociationRegistrationHistory(
            AssociationRegistrationId,
            fromStatus,
            toStatus,
            reason,
            changedByAccountId,
            changedAt));
        Touch(changedAt);
    }

    private void Touch(DateTimeOffset updatedAt)
    {
        UpdatedAt = updatedAt.ToUniversalTime();
        Version++;
    }

    private void EnsureStatus(
        string operation,
        params AssociationRegistrationStatus[] allowedStatuses)
    {
        if (!allowedStatuses.Contains(Status))
        {
            throw new DomainValidationException(
                $"Cannot {operation} while registration status is {Status}.");
        }
    }

    private static void ValidateOptionalPlanVersionId(Guid? requestedPlanVersionId)
    {
        if (requestedPlanVersionId.HasValue)
        {
            Guard.NotEmpty(requestedPlanVersionId.Value, nameof(RequestedPlanVersionId));
        }
    }
}
