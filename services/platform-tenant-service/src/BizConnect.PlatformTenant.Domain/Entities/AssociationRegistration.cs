
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class AssociationRegistration
{
    public Guid AssociationRegistrationId { get; set; }
    public Guid SubmittedByAccountId { get; set; }
    public string LegalName { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string ContactEmail { get; set; } = string.Empty;
    public string? ContactPhone { get; set; }
    public string? AddressText { get; set; }
    public string RepresentativeName { get; set; } = string.Empty;
    public string RepresentativeEmail { get; set; } = string.Empty;
    public Guid? RequestedPlanVersionId { get; set; }
    public AssociationRegistrationStatus Status { get; set; }
    public Guid? ApprovedTenantId { get; set; }
    public DateTimeOffset? EstablishedAt { get; set; }
    public Guid? EstablishedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
    public PlanVersion? RequestedPlanVersion { get; set; }
    public List<AssociationRegistrationHistory> History { get; set; } = [];
}
